using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>Recordings in the real database: what is saved, read, listed and deleted.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesRecordingsTests
{
    private static readonly RecordingSettingsDto Everything = new();

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>What the brain saw before every step is the state that the API gives after the step before it.</summary>
    [TestMethod]
    public async Task ChangesGiveTheStateAfterEveryStep()
    {
        const int episodes = 10;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var seen = Enumerable.Range(1, episodes).ToDictionary(number => number, _ => new List<string>());
        scenario.Brain.Observes = (key, observation) => seen[key.Number].Add(Describe(
            observation.GridWidth,
            observation.GridHeight,
            observation.VisibleCells.SelectMany(
                cell => cell.Objects, (cell, item) => (item.Kind.ToString(), cell.Position.X, cell.Position.Y))));
        var series = await scenario.RunSeriesAsync(
            new StartSeriesDto { Episodes = episodes, Seed = 99, VisionRadius = -1, Recording = Everything });
        scenario.Brain.Observes = (_, _) => { };

        var runner = scenario.Host.Services.GetService(typeof(IEpisodeRunner)) as IEpisodeRunner;
        for (var number = 1; number <= episodes; number++)
        {
            var recording = await scenario.ReadAsync<RecordingDto>($"/series/{series.Id}/recordings/{number}");
            var objects = recording.Body.InitialState.Objects!.ToDictionary(item => item!.Id!.Value, item => item!);
            var states = new List<string> { DescribeObjects() };
            foreach (var step in recording.Body.Steps)
            {
                foreach (var change in step.Changes)
                {
                    objects[change.Id] = objects[change.Id] with { X = change.X, Y = change.Y };
                }

                states.Add(DescribeObjects());
            }

            Assert.AreSequenceEqual(seen[number], states.SkipLast(1));
            var actor = objects.Values.Single(item => item.Kind == "actor");
            var exit = objects.Values.Single(item => item.Kind == "exit");
            Assert.AreEqual(recording.Summary.Outcome == "ExitReached", (actor.X, actor.Y) == (exit.X, exit.Y));

            var key = new EpisodeKey(series.Seed, number);
            var direct = await runner!.RunAsync(
                new EpisodeSetup { Seed = key.Seed, Map = new MapSettings() }, new NoListener(), TestContext.CancellationToken);
            var summary = recording.Summary;
            Assert.AreEqual(
                (direct.Outcome.ToString(), direct.Turns, direct.Steps, direct.BlockedSteps, direct.ShortestPath, direct.Seed),
                (summary.Outcome, summary.Turns, summary.Steps, summary.BlockedSteps, summary.ShortestPath, summary.Seed));
            Assert.HasCount(direct.Steps, recording.Body.Steps);

            string DescribeObjects() => Describe(
                recording.Body.InitialState.Width!.Value,
                recording.Body.InitialState.Height!.Value,
                objects.Values.Select(item => (item.Kind!, item.X!.Value, item.Y!.Value)));
        }

        static string Describe(int width, int height, IEnumerable<(string Kind, int X, int Y)> objects) =>
            $"{width}x{height}: " + string.Join(
                ", ", objects.Select(item => $"{item.Kind.ToLowerInvariant()} {item.X} {item.Y}").Order());
    }

    /// <summary>The database applies the same filter as the run: just inside, on and just outside every limit.</summary>
    [TestMethod]
    public async Task NumberOfMatchingResultsIsCountedByTheDatabase()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.BringToAsync("Running");
        var won = new RecordingSettingsDto { Outcome = "ExitReached" };
        var lost = new RecordingSettingsDto { Outcome = "TurnLimitReached" };
        foreach (var (recording, expected) in new[]
        {
            (Everything, 9),
            (Everything with { StepsFrom = 3, StepsTo = 5 }, 5),
            (Everything with { StepsTo = 2 }, 1),
            (Everything with { StepsFrom = 6 }, 3),
            (Everything with { PathFrom = 1.5m, PathTo = 2.5m }, 3),
            // 4 steps on a path of 3 are 1.333...
            (Everything with { PathTo = 1.49m }, 2),
            (Everything with { PathTo = 1.33m }, 1),
            (Everything with { PathFrom = 1.34m, PathTo = 1.5m }, 1),
            (Everything with { PathFrom = 1 }, 6),
            (Everything with { PathFrom = 100_000 }, 0),
            (lost with { StepsFrom = 6 }, 2),
            (lost with { StepsTo = 5 }, 0),
            (won with { StepsFrom = 3, StepsTo = 5, PathFrom = 2, PathTo = 3 }, 2),
        })
        {
            var id = (await scenario.StartSeriesAsync(
                new StartSeriesDto { Episodes = 20, Seed = 1, Recording = recording with { Maximum = 1 } })).Id;
            await SavedRows.InsertResultsAsync(
                scenario,
                id,
                1,
                [
                    new(true, 1, 2, 0, 2), new(true, 1, 3, 0, 2), new(true, 2, 4, 0, 2), new(true, 2, 5, 0, 2),
                    new(true, 2, 6, 0, 2), new(true, 2, 4, 0, 3), new(true, 2, 5, 0, null), new(false, 2, 6, 0, 2),
                    new(false, 2, 6, 0, 2),
                ]);

            var list = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");

            Assert.AreEqual((0, 1, expected), (list.Total, list.Maximum, list.Matching), recording.ToString());
        }
    }

    /// <summary>The database refuses the save with the third recording as a whole.</summary>
    [TestMethod]
    public async Task ResultAndRecordingAreSavedTogetherOrNotAtAll()
    {
        const int maximum = 6;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Holds = key => key.Number > 2;
        var id = (await scenario.StartSeriesAsync(new StartSeriesDto
        {
            Episodes = 15,
            Seed = 5,
            Threads = 1,
            Recording = new RecordingSettingsDto { Maximum = maximum },
        })).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 2, TestContext.CancellationToken);
        await scenario.ExecuteAsync(
            """
            CREATE FUNCTION public.reject_recording() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'rejected by the test';
            END $$;
            CREATE TRIGGER reject_recording BEFORE INSERT ON simulation.recordings
                FOR EACH ROW EXECUTE FUNCTION public.reject_recording();
            """);

        scenario.Brain.Release(key => key.Number > 4);
        var interrupted = await scenario.WaitForStateAsync(id, "Interrupted");

        Assert.AreEqual((2, 2), (interrupted.Done, interrupted.Recordings));
        Assert.AreSequenceEqual([1, 2], await scenario.GetSavedNumbersAsync(id));
        Assert.AreSequenceEqual([1, 2], await GetRecordedAsync(scenario, id));

        await scenario.ExecuteAsync("DROP TRIGGER reject_recording ON simulation.recordings");
        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
        scenario.Brain.Holds = key => key.Number > 4;
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));

        // The same again with a stop and with a shutdown of Host: whatever is saved has its recording.
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 4, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        Assert.AreSequenceEqual([1, 2, 3, 4], await scenario.GetSavedNumbersAsync(id));
        Assert.AreSequenceEqual([1, 2, 3, 4], await GetRecordedAsync(scenario, id));
        scenario.Brain.Release(key => key.Number > 5);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((scenario.Brain.Started.Any(key => key.Number == 6), "Episode 6 has not started.")),
            TestContext.CancellationToken);
        await scenario.RestartAsync();
        Assert.AreEqual("Interrupted", (await scenario.GetAsync(id)).State);
        Assert.AreSequenceEqual([1, 2, 3, 4, 5], await scenario.GetSavedNumbersAsync(id));
        Assert.AreSequenceEqual([1, 2, 3, 4, 5], await GetRecordedAsync(scenario, id));

        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        await scenario.WaitForStateAsync(id, "Completed");
        Assert.AreSequenceEqual(Enumerable.Range(1, 15), await scenario.GetSavedNumbersAsync(id));
        Assert.AreSequenceEqual(Enumerable.Range(1, maximum), await GetRecordedAsync(scenario, id));
        Assert.AreEqual(15, (await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings")).Matching);
    }

    [TestMethod]
    public async Task SavedRecordingOfVersion1IsAnsweredAndADamagedOneIsAnError()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var fixture = SavedRows.ReadFixture("recording-v1.json");
        const long seed = 77;
        var id = await SavedRows.InsertSeriesAsync(
            scenario, [.. Enumerable.Repeat(new ResultRow(true, 4, 11, 1, 5), 8)], seed: seed, recordingMaximum: 100);
        (int Version, string Body)[] rows =
        [
            (1, fixture),
            (5, fixture),
            (0, fixture),
            (1, fixture.Replace("\"height\": 3,", "", StringComparison.Ordinal)),
            (1, fixture.Replace("\"number\": 5,", "\"number\": 6,", StringComparison.Ordinal)),
            (1, fixture.Replace("[{ \"id\": 7, \"x\": 3,", "[{ \"id\": 8, \"x\": 3,", StringComparison.Ordinal)),

            // Version 1 does not know the diagonal moves.
            (1, fixture.Replace("\"action\": \"stay\"", "\"action\": \"up-left\"", StringComparison.Ordinal)),
            (1, fixture),
        ];
        for (var index = 0; index < rows.Length; index++)
        {
            Assert.AreEqual(index is 0 or 1 or 2 or 7, rows[index].Body == fixture);
            await scenario.ExecuteAsync(
                $"""
                INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
                VALUES ({id}, {index + 1}, {rows[index].Version}, '2026-12-22 10:00:00+00', '{rows[index].Body}')
                """);
        }

        // The answer is the content of the file, and that no step has probabilities.
        var content = JsonNode.Parse(fixture)!;
        foreach (var step in content["steps"]!.AsArray())
        {
            step!["probabilities"] = null;
        }

        var expected = JsonElement.Parse(content.ToJsonString());
        foreach (var number in new[] { 1, 8 })
        {
            var answer = await scenario.ReadAsync<JsonElement>($"/series/{id}/recordings/{number}");
            Assert.IsTrue(JsonElement.DeepEquals(expected, answer.GetProperty("body")), answer.ToString());
            Assert.AreEqual(
                new RecordingSummaryDto
                {
                    Episode = number,
                    Outcome = "ExitReached",
                    CaughtBy = null,
                    Turns = 4,
                    Steps = 11,
                    AllSteps = 11,
                    BlockedSteps = 1,
                    ShortestPath = 5,
                    Seed = new EpisodeKey(seed, number).Seed,
                    Saved = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero),
                },
                answer.GetProperty("summary").Deserialize<RecordingSummaryDto>(JsonSerializerOptions.Web));
        }

        Assert.AreEqual(0, CountErrors());
        var errors = 0;
        for (var number = 2; number <= 7; number++)
        {
            Assert.AreEqual(
                (HttpStatusCode.InternalServerError, "RecordingUnreadable"),
                await scenario.SendForCodeAsync(HttpMethod.Get, $"/{id}/recordings/{number}"));
            Assert.AreEqual(++errors, CountErrors(), $"Reading {number}");
            var (status, body) = await scenario.PostSeriesAsync(
                $$$"""{"episodes":1,"startFrom":{"seriesId":{{{id}}},"episode":{{{number}}},"step":0}}""");
            Assert.AreEqual(HttpStatusCode.InternalServerError, status);
            Assert.Contains("\"RecordingUnreadable\"", body);
            Assert.AreEqual(++errors, CountErrors(), $"Starting from {number}");
        }

        Assert.AreSequenceEqual(["1"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
        var list = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");
        Assert.AreSequenceEqual(Enumerable.Range(1, 8), list.Items.Select(item => item.Episode));
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}/recordings"));
        Assert.IsEmpty(await GetRecordedAsync(scenario, id));
        Assert.HasCount(8, await scenario.GetSavedNumbersAsync(id));

        // The request line of Serilog is an Error for every 500 too, but it has no exception.
        int CountErrors() =>
            scenario.Events.Count(entry => entry is { Level: LogEventLevel.Error, Exception: not null });
    }

    /// <summary>
    /// The JSON has the right form, but no episode can have had this state. It is the fault of the saved data, not of the
    /// request, also when a series is started from it.
    /// </summary>
    [TestMethod]
    public async Task SavedRecordingWithAnImpossibleStateIsAnErrorOfTheServer()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var fixture = SavedRows.ReadFixture("recording-v1.json");
        (string Name, string Old, string Changed)[] damages =
        [
            ("Object outside the grid", "\"x\": 2, \"y\": 2 }", "\"x\": 4, \"y\": 2 }"),
            ("Width 0", "\"width\": 4", "\"width\": 0"),
            ("Width too small for the objects", "\"width\": 4", "\"width\": 3"),
            ("Higher than the limit", "\"height\": 3", "\"height\": 101"),
            ("No exit", "\"kind\": \"exit\"", "\"kind\": \"block\""),
            ("Change to outside the grid", "\"x\": 2, \"y\": 1 }", "\"x\": -7, \"y\": 900 }"),
        ];
        var id = await SavedRows.InsertSeriesAsync(
            scenario, [.. Enumerable.Repeat(new ResultRow(true, 4, 11, 1, 5), damages.Length)], recordingMaximum: 100);
        for (var index = 0; index < damages.Length; index++)
        {
            var (name, old, changed) = damages[index];
            Assert.HasCount(2, fixture.Split(old), name);
            await scenario.ExecuteAsync(
                $"""
                INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
                VALUES ({id}, {index + 1}, 1, now(), '{fixture.Replace(old, changed, StringComparison.Ordinal)}')
                """);
        }

        var errors = 0;
        for (var number = 1; number <= damages.Length; number++)
        {
            var name = damages[number - 1].Name;
            Assert.AreEqual(
                (HttpStatusCode.InternalServerError, "RecordingUnreadable"),
                await scenario.SendForCodeAsync(HttpMethod.Get, $"/{id}/recordings/{number}"),
                name);
            Assert.AreEqual(++errors, CountErrors(), $"{name}: reading");

            // Before the damaged step, on it, and on the exit, which is an error of the request in an intact recording.
            foreach (var step in new[] { 0, 10, 11 })
            {
                var (status, body) = await scenario.PostSeriesAsync(
                    $$$"""{"episodes":1,"startFrom":{"seriesId":{{{id}}},"episode":{{{number}}},"step":{{{step}}}}}""");
                Assert.AreEqual(HttpStatusCode.InternalServerError, status, $"{name}, step {step}: {body}");
                Assert.AreEqual("RecordingUnreadable", JsonElement.Parse(body).GetProperty("code").GetString());
                Assert.AreEqual(++errors, CountErrors(), $"{name}: starting from step {step}");
            }
        }

        Assert.AreSequenceEqual(["1"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
        Assert.AreSequenceEqual(Enumerable.Range(1, damages.Length), await GetRecordedAsync(scenario, id));
        var list = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");
        Assert.HasCount(damages.Length, list.Items);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}/recordings"));
        Assert.IsEmpty(await GetRecordedAsync(scenario, id));

        // Without the request line of Serilog, see above.
        int CountErrors() =>
            scenario.Events.Count(entry => entry is { Level: LogEventLevel.Error, Exception: not null });
    }

    [TestMethod]
    public async Task DeletedRecordingsLeaveTheResultsAndTheFigures()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var dto = new StartSeriesDto
        {
            Episodes = 6, Seed = 3, Threads = 1, Recording = new RecordingSettingsDto { Maximum = 2 },
        };
        scenario.Brain.Holds = key => key.Number > 3;
        var id = (await scenario.StartSeriesAsync(dto)).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 3, TestContext.CancellationToken);

        // Refused while it runs.
        Assert.AreEqual(
            (HttpStatusCode.Conflict, "SeriesStateConflict"),
            await scenario.SendForCodeAsync(HttpMethod.Delete, $"/{id}/recordings"));
        Assert.AreSequenceEqual([1, 2], await GetRecordedAsync(scenario, id));
        Assert.AreEqual("Running", (await scenario.GetAsync(id)).State);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        var results = await scenario.GetSnapshotAsync(id);
        var figures = await GetFiguresAsync();

        // A deletion that fails.
        await scenario.ExecuteAsync(
            """
            CREATE FUNCTION public.reject_deletion() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'rejected by the test';
            END $$;
            CREATE TRIGGER reject_deletion BEFORE DELETE ON simulation.recordings
                FOR EACH ROW WHEN (OLD.number = 2) EXECUTE FUNCTION public.reject_deletion();
            """);
        Assert.AreEqual(
            (HttpStatusCode.ServiceUnavailable, "DatabaseLost"),
            await scenario.SendForCodeAsync(HttpMethod.Delete, $"/{id}/recordings"));
        Assert.AreSequenceEqual([1, 2], await GetRecordedAsync(scenario, id));
        Assert.IsEmpty(GetDeletionMessages());
        await scenario.ExecuteAsync("DROP TRIGGER reject_deletion ON simulation.recordings");
        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);

        for (var time = 0; time < 2; time++)
        {
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}/recordings"));
            Assert.IsEmpty(await GetRecordedAsync(scenario, id));
            Assert.AreSequenceEqual(results, await scenario.GetSnapshotAsync(id));
            Assert.AreEqual(figures, await GetFiguresAsync());
        }

        Assert.AreSequenceEqual(
            [$"2 recordings of series {id} deleted", $"0 recordings of series {id} deleted"], GetDeletionMessages());

        // New places, but not for the episodes that have a result.
        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        await scenario.WaitForStateAsync(id, "Completed");
        Assert.AreSequenceEqual([4, 5], await GetRecordedAsync(scenario, id));
        var list = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");
        Assert.AreEqual((2, 2, 6), (list.Total, list.Maximum, list.Matching));

        // A cancel leaves nothing at all.
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}"));
        Assert.AreSequenceEqual(["0 0 0"], await scenario.QueryAsync(
            """
            SELECT concat_ws(' ', (SELECT count(*) FROM simulation.series),
                (SELECT count(*) FROM simulation.episode_results), (SELECT count(*) FROM simulation.recordings))
            """));

        // The numbers of the series itself are part of the snapshot.
        async Task<string> GetFiguresAsync() => JsonSerializer.Serialize(
            (await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}")).Series.Single() with { Series = null! });

        string[] GetDeletionMessages() =>
        [
            .. scenario.Events
                .Where(entry => entry.MessageTemplate.Text.Contains("recordings of series", StringComparison.Ordinal))
                .Select(entry => entry.RenderMessage(System.Globalization.CultureInfo.InvariantCulture)),
        ];
    }

    /// <summary>
    /// Spec 0021, AC-8: a stopped series with all its recordings loses two of them, and gets exactly these two places again.
    /// </summary>
    [TestMethod]
    public async Task SingleRecordingsAreDeletedAndTheirPlacesFilledAgain()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Holds = key => key.Number > 5;
        var id = (await scenario.StartSeriesAsync(new StartSeriesDto
        {
            Episodes = 12, Seed = 3, Threads = 1, Recording = new RecordingSettingsDto { Maximum = 4 },
        })).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 5, TestContext.CancellationToken);
        Assert.AreEqual((HttpStatusCode.Conflict, "SeriesStateConflict"), await DeleteAsync(2));
        Assert.AreSequenceEqual([1, 2, 3, 4], await GetRecordedAsync(scenario, id));
        Assert.AreEqual("Running", (await scenario.GetAsync(id)).State);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        var results = await scenario.GetSnapshotAsync(id);
        var others = await GetOthersAsync();
        var figures = await scenario.ReadAsync<JsonElement>("/statistics/series");

        Assert.AreEqual((HttpStatusCode.NoContent, null), await DeleteAsync(2));
        Assert.AreEqual((HttpStatusCode.NoContent, null), await DeleteAsync(3));

        Assert.AreSequenceEqual([1, 4], await GetRecordedAsync(scenario, id));
        Assert.AreSequenceEqual([1L, 4], (await scenario.ReadAsync<ListedRowDto[]>($"/series/{id}/recordings/ids")).Select(row => row.Id));
        Assert.AreSequenceEqual(results, await scenario.GetSnapshotAsync(id));
        Assert.AreSequenceEqual(others, await GetOthersAsync());
        Assert.AreEqual($"{figures}", $"{await scenario.ReadAsync<JsonElement>("/statistics/series")}");

        // It cannot be deleted, watched or played any more. The first answer is what the UI counts as deleted.
        Assert.AreEqual((HttpStatusCode.NotFound, "RecordingNotFound"), await DeleteAsync(2));
        Assert.AreEqual(
            (HttpStatusCode.NotFound, "RecordingNotFound"), await scenario.SendForCodeAsync(HttpMethod.Get, $"/{id}/recordings/2/steps"));
        var (status, body) = await scenario.PostSeriesAsync(
            $$$"""{"episodes":1,"startFrom":{"seriesId":{{{id}}},"episode":2,"step":0}}""");
        Assert.AreEqual(HttpStatusCode.NotFound, status);
        Assert.Contains("\"RecordingNotFound\"", body);

        // Resumed between two deletions.
        scenario.Brain.Release(key => key.Number > 10);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        Assert.AreEqual((HttpStatusCode.Conflict, "SeriesStateConflict"), await DeleteAsync(4));
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 10, TestContext.CancellationToken);
        Assert.AreSequenceEqual([1, 4, 6, 7], await GetRecordedAsync(scenario, id));
        scenario.Brain.Release();
        Assert.AreEqual(4, (await scenario.WaitForStateAsync(id, "Completed")).Recordings);
        Assert.AreSequenceEqual([1, 4, 6, 7], await GetRecordedAsync(scenario, id));
        Assert.AreEqual((HttpStatusCode.NotFound, "SeriesNotFound"), await scenario.SendForCodeAsync(HttpMethod.Delete, "/99/recordings/1"));

        Task<(HttpStatusCode, string?)> DeleteAsync(int number) =>
            scenario.SendForCodeAsync(HttpMethod.Delete, $"/{id}/recordings/{number}");

        Task<string[]> GetOthersAsync() => scenario.QueryAsync(
            "SELECT concat_ws(' ', to_jsonb(item), xmin) FROM simulation.recordings item WHERE number IN (1, 4) ORDER BY number");
    }

    /// <summary>The unit tests hold each of the two back in the middle; here the database decides.</summary>
    [TestMethod]
    public async Task DeletionAtTheMomentOfAStartIsCompleteOrRefused()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var answers = new List<HttpStatusCode>();
        for (var round = 0; round < 10; round++)
        {
            var seed = 100 + round;
            scenario.Brain.Holds = key => key.Number > 2;
            var id = (await scenario.StartSeriesAsync(new StartSeriesDto
            {
                Episodes = 6, Seed = seed, Threads = 1, Recording = new RecordingSettingsDto { Maximum = 2 },
            })).Id;
            await scenario.Host.WaitForSeriesAsync(id, series => series.Done == 2, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));

            // The worker chooses the series at once after the resume. Its episodes wait, so it is still running.
            var resume = scenario.SendAsync(HttpMethod.Post, $"/{id}/resume");
            if (round % 2 == 0)
            {
                Assert.AreEqual(HttpStatusCode.NoContent, await resume);
            }

            var answer = await scenario.SendAsync(HttpMethod.Delete, $"/{id}/recordings");
            Assert.AreEqual(HttpStatusCode.NoContent, await resume);
            answers.Add(answer);
            Assert.IsTrue(answer is HttpStatusCode.NoContent or HttpStatusCode.Conflict, answer.ToString());
            scenario.Brain.Release();
            await scenario.WaitForStateAsync(id, "Completed");

            Assert.AreSequenceEqual(
                answer == HttpStatusCode.Conflict ? [1, 2] : [3, 4], await GetRecordedAsync(scenario, id), $"Round {round}");
        }

        TestContext.WriteLine($"Deleted: {answers.Count(answer => answer == HttpStatusCode.NoContent)} of {answers.Count}");
    }

    [TestMethod]
    public async Task ListHasPagesWithoutBodies()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var id = (await scenario.RunSeriesAsync(
            new StartSeriesDto { Episodes = 30, Seed = 3, Recording = new RecordingSettingsDto { Maximum = 25 } })).Id;
        var without = (await scenario.RunSeriesAsync(new StartSeriesDto { Episodes = 2, Seed = 4 })).Id;
        var recorded = await GetRecordedAsync(scenario, id);
        Assert.HasCount(25, recorded);

        var first = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");
        var second = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings?skip=20");
        Assert.AreSequenceEqual(recorded.Take(20), first.Items.Select(item => item.Episode));
        Assert.AreSequenceEqual(recorded.Skip(20), second.Items.Select(item => item.Episode));
        Assert.AreEqual((25, 25, 30), (second.Total, second.Maximum, second.Matching));
        Assert.HasCount(25, (await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings?take=100")).Items);
        Assert.IsEmpty((await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings?skip=25")).Items);
        var text = await scenario.Host.Client.GetStringAsync(
            $"/api/series/{id}/recordings?take=100", TestContext.CancellationToken);
        Assert.DoesNotContain("initialState", text);
        Assert.DoesNotContain("\"steps\":[", text);

        var none = await scenario.ReadAsync<RecordingListDto>($"/series/{without}/recordings");
        Assert.AreEqual((0, null, null, 0), (none.Total, none.Maximum, none.Matching, none.Items.Count));

        (HttpMethod Method, string Path, HttpStatusCode Status, string Code)[] errors =
        [
            (HttpMethod.Get, $"/{id}/recordings?skip=-1", HttpStatusCode.BadRequest, "ValidationFailed"),
            (HttpMethod.Get, $"/{id}/recordings?take=0", HttpStatusCode.BadRequest, "ValidationFailed"),
            (HttpMethod.Get, $"/{id}/recordings?take=101", HttpStatusCode.BadRequest, "ValidationFailed"),
            (HttpMethod.Get, "/99/recordings", HttpStatusCode.NotFound, "SeriesNotFound"),
            (HttpMethod.Get, "/99/recordings/1", HttpStatusCode.NotFound, "SeriesNotFound"),
            (HttpMethod.Get, $"/{id}/recordings/31", HttpStatusCode.NotFound, "RecordingNotFound"),
            (HttpMethod.Get, $"/{without}/recordings/1", HttpStatusCode.NotFound, "RecordingNotFound"),
            (HttpMethod.Delete, "/99/recordings", HttpStatusCode.NotFound, "SeriesNotFound"),
        ];
        foreach (var (method, path, status, code) in errors)
        {
            Assert.AreEqual((status, code), await scenario.SendForCodeAsync(method, path), path);
        }

        using var unknown = await scenario.Host.Client.GetAsync(
            $"/api/statistics?seriesId={id}&seriesId=99", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Contains("SeriesNotFound", await unknown.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task EveryLimitOfTheFilterIsSavedAndNothingOutsideIs()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.BringToAsync("Running");
        RecordingSettingsDto[] valid =
        [
            new() { Outcome = "ExitReached", StepsFrom = 1, StepsTo = 100_000, PathFrom = 1, PathTo = 100_000, Maximum = 1 },
            new() { StepsFrom = 100_000, StepsTo = 100_000, PathFrom = 99_999.99m, PathTo = 99_999.99m, Maximum = 1000 },
            new() { PathFrom = 1.01m, PathTo = 1.01m, Maximum = 100 },
            new() { Outcome = "TurnLimitReached", StepsFrom = 1, StepsTo = 1, Maximum = 2, WithProbabilities = true },
        ];
        foreach (var recording in valid)
        {
            var started = await scenario.StartSeriesAsync(new StartSeriesDto { Episodes = 1, Seed = 1, Recording = recording });
            Assert.AreEqual(
                recording with { WithProbabilities = recording.WithProbabilities ?? false },
                (await scenario.GetAsync(started.Id)).Recording);
        }

        var series = await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series");
        foreach (var (recording, field) in new[]
        {
            ("""{"stepsFrom":0}""", "stepsFrom"), ("""{"stepsTo":100001}""", "stepsTo"),
            ("""{"pathFrom":0.99}""", "pathFrom"), ("""{"pathTo":100000.01}""", "pathTo"),
            ("""{"pathTo":1.005}""", "pathTo"), ("""{"maximum":0}""", "maximum"), ("""{"maximum":1001}""", "maximum"),
            ("""{"stepsFrom":3,"stepsTo":2}""", "stepsFrom"), ("""{"pathFrom":3,"pathTo":2.99}""", "pathFrom"),
            ("""{"outcome":"TurnLimitReached","pathTo":2}""", "outcome"),
        })
        {
            var (status, body) = await scenario.PostSeriesAsync($$"""{"episodes":1,"recording":{{recording}}}""");
            Assert.AreEqual(HttpStatusCode.BadRequest, status, recording);
            Assert.Contains($"\"recording.{field}\"", body);
        }

        Assert.AreSequenceEqual(series, await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));
    }

    private static async Task<int[]> GetRecordedAsync(SeriesScenario scenario, long id) =>
    [
        .. (await scenario.QueryAsync(
            $"SELECT number::text FROM simulation.recordings r WHERE series_id = {id} ORDER BY r.number")).Select(int.Parse),
    ];

    private sealed class NoListener : IEpisodeListener
    {
        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
