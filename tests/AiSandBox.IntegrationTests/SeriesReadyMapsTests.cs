using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiSandBox.Api.Dtos;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>Series on a ready map with the real database, from a step of a recording and from JSON.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesReadyMapsTests
{
    private static readonly RecordingSettingsDto Everything = new();

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    /// <summary>Step 0, a middle step and the last step of a lost episode.</summary>
    [TestMethod]
    public async Task EveryEpisodeStartsFreshFromTheStep()
    {
        const int episodes = 20;
        const int maxTurns = 4;
        const int speed = 3;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var (source, summary) = await RecordAsync(scenario, "TurnLimitReached", maxTurns);
        Assert.AreEqual(maxTurns, summary.Turns);
        var body = (await scenario.ReadAsync<RecordingDto>($"/series/{source}/recordings/{summary.Episode}")).Body;

        foreach (var step in new[] { 0, (summary.Steps / 2) + 1, summary.Steps })
        {
            var expected = body.InitialState.Objects!.ToArray();
            foreach (var change in body.Steps.Take(step).SelectMany(item => item.Changes))
            {
                var index = Array.FindIndex(expected, item => item!.Id == change.Id);
                expected[index] = expected[index]! with { X = change.X, Y = change.Y };
            }

            var series = await scenario.RunSeriesAsync(new StartSeriesDto
            {
                Episodes = episodes,
                Seed = 1 + step,
                MaxTurns = maxTurns,
                Recording = Everything,
                StartFrom = new StartFromDto { SeriesId = source, Episode = summary.Episode, Step = step },
            });

            Assert.AreEqual((episodes, 0, 0), (series.Won + series.Lost, series.Failed, series.Left));
            Assert.HasCount(episodes, await scenario.GetSavedNumbersAsync(series.Id));
            var firstActions = new HashSet<string>();
            for (var number = 1; number <= episodes; number++)
            {
                var played = await scenario.ReadAsync<RecordingDto>($"/series/{series.Id}/recordings/{number}");
                Assert.AreSequenceEqual(expected, played.Body.InitialState.Objects!, $"Step {step}, episode {number}");
                var steps = played.Body.Steps;
                Assert.AreEqual((1, 1), (steps[0].Number, steps[0].Turn));

                // The first turn is a whole one. A stay ends it.
                var firstTurn = steps.Take(speed).TakeWhile(item => item.Action != "stay").Count();
                Assert.AreEqual(
                    Math.Min(firstTurn + 1, Math.Min(speed, steps.Count)), steps.Count(item => item.Turn == 1));
                Assert.AreEqual(
                    (steps.Count, steps[^1].Turn, steps.Count(item => item.Result == "blocked")),
                    (played.Summary.Steps, played.Summary.Turns, played.Summary.BlockedSteps));

                // One action of each, so that a different length alone does not count.
                firstActions.Add(steps[0].Action);
            }

            Assert.IsGreaterThan(1, firstActions.Count);
        }
    }

    [TestMethod]
    public async Task SourceThatIsNotValidSavesNothing()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var (source, won) = await RecordAsync(scenario, "ExitReached", maxTurns: 200);
        const string count = """
            SELECT concat_ws(' ', (SELECT count(*) FROM simulation.series), (SELECT count(*) FROM simulation.ready_maps),
                (SELECT count(*) FROM simulation.episode_results))
            """;
        var before = await scenario.QueryAsync(count);
        const string map = """
            "map":{"width":2,"height":1,"objects":[{"id":1,"kind":"actor","x":0,"y":0},{"id":2,"kind":"exit","x":1,"y":0}]}
            """;
        var valid = From(source, won.Episode, 0);
        (string Values, HttpStatusCode Status, string Code, string? Field)[] cases =
        [
            // A step on the exit, and what does not exist.
            (From(source, won.Episode, won.Steps), HttpStatusCode.BadRequest, "InvalidEpisodeSetup", "startFrom"),
            (From(source, won.Episode, won.Steps + 1), HttpStatusCode.NotFound, "RecordingStepNotFound", null),
            (From(source, 1000, 0), HttpStatusCode.NotFound, "RecordingNotFound", null),
            (From(99, 1, 0), HttpStatusCode.NotFound, "SeriesNotFound", null),

            // A step that is negative or missing.
            (From(source, won.Episode, -1), HttpStatusCode.BadRequest, "ValidationFailed", "startFrom.step"),
            (valid.Replace(",\"step\":0", "", StringComparison.Ordinal),
                HttpStatusCode.BadRequest, "ValidationFailed", "startFrom.step"),

            // Two sources, also with a default or 0.
            ($"{valid},{map}", HttpStatusCode.BadRequest, "ValidationFailed", "map"),
            .. from ready in new[] { map, valid }
               from value in new[] { ("width", 10), ("height", 10), ("blockSharePercent", 0), ("blockSharePercent", 20) }
               select ($"{ready},\"{value.Item1}\":{value.Item2}", HttpStatusCode.BadRequest, "ValidationFailed", value.Item1),
        ];

        foreach (var (values, status, code, field) in cases)
        {
            var (actual, body) = await scenario.PostSeriesAsync($$"""{"episodes":1,{{values}}}""");
            Assert.AreEqual(status, actual, $"{values}: {body}");
            var problem = JsonElement.Parse(body);
            Assert.AreEqual(code, problem.GetProperty("code").GetString(), values);
            Assert.IsTrue(field is null || problem.GetProperty("errors").TryGetProperty(field, out _), body);
        }

        Assert.AreSequenceEqual(before, await scenario.QueryAsync(count));

        // The two sources themselves are right.
        scenario.Brain.Know(1, 1);
        foreach (var ready in new[] { map, From(source, won.Episode, won.Steps - 1) })
        {
            var (status, body) = await scenario.PostSeriesAsync($$"""{"episodes":1,"seed":1,{{ready}}}""");
            Assert.AreEqual(HttpStatusCode.Created, status, body);
        }

        static string From(long series, int episode, int step) =>
            $"\"startFrom\":{{\"seriesId\":{series},\"episode\":{episode},\"step\":{step}}}";
    }

    /// <summary>The rules of spec 0004 for a ready state. Every case is a small change of a valid one.</summary>
    [TestMethod]
    public async Task InvalidStateAsJsonIsRejectedWithItsProblem()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        const string valid = """
            {"width":3,"height":2,"objects":[
              {"id":1,"kind":"actor","x":0,"y":0},{"id":2,"kind":"exit","x":2,"y":1},{"id":3,"kind":"block","x":1,"y":0}]}
            """;
        (string Name, Action<JsonNode, JsonArray> Change, string Problem)[] cases =
        [
            ("Width below the limit", (state, _) => state["width"] = 1, "size"),
            ("Width above the limit", (state, _) => state["width"] = 151, "size"),
            ("Height below the limit", (state, _) => state["height"] = 0, "size"),
            ("Height above the limit", (state, _) => state["height"] = 101, "size"),
            ("No objects", (_, objects) => objects.Clear(), "Actor"),
            ("No actor", (_, objects) => objects.RemoveAt(0), "Actor"),
            ("Two actors", (_, objects) => Add(objects, 4, "actor", 0, 1), "Actor"),
            ("No exit", (_, objects) => objects.RemoveAt(1), "Exit"),
            ("Two exits", (_, objects) => Add(objects, 4, "exit", 0, 1), "Exit"),
            ("Repeated id", (_, objects) => objects[2]!["id"] = 2, "more than once"),
            ("Id 0", (_, objects) => objects[0]!["id"] = 0, "below 1"),
            ("Negative id", (_, objects) => objects[2]!["id"] = -3, "below 1"),
            ("Left of the grid", (_, objects) => objects[2]!["x"] = -1, "outside"),
            ("Right of the grid", (_, objects) => objects[2]!["x"] = 3, "outside"),
            ("Below the grid", (_, objects) => objects[2]!["y"] = -1, "outside"),
            ("Above the grid", (_, objects) => objects[2]!["y"] = 2, "outside"),
            ("Two blocks in a cell", (_, objects) => Add(objects, 4, "block", 1, 0), "not passable"),
            ("Actor in the cell of a block", (_, objects) => objects[2]!["x"] = 0, ""),
            ("Block on the exit", (_, objects) => (objects[2]!["x"], objects[2]!["y"]) = (2, 1), ""),
            ("Actor on the exit", (_, objects) => (objects[0]!["x"], objects[0]!["y"]) = (2, 1), "already on the exit"),
            ("Wall before the exit", (_, objects) => Add(objects, 4, "block", 1, 1), "no path"),
        ];

        foreach (var (name, change, problem) in cases)
        {
            var state = JsonNode.Parse(valid)!;
            change(state, state["objects"]!.AsArray());

            var (status, body) = await scenario.PostSeriesAsync($$"""{"episodes":1,"map":{{state.ToJsonString()}}}""");

            Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{name}: {body}");
            var answer = JsonElement.Parse(body);
            Assert.AreEqual("InvalidEpisodeSetup", answer.GetProperty("code").GetString(), name);
            Assert.Contains(problem, answer.GetProperty("errors").GetProperty("map")[0].GetString()!, name);
        }

        // An unknown kind has no value in the contract, so the answer names the object.
        var (unknown, text) = await scenario.PostSeriesAsync(
            $$"""{"episodes":1,"map":{{valid.Replace("block", "door", StringComparison.Ordinal)}}}""");
        Assert.AreEqual(HttpStatusCode.BadRequest, unknown);
        Assert.Contains("map.objects[2].kind", text);
        Assert.AreSequenceEqual(["0"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series"));

        static void Add(JsonArray objects, int id, string kind, int x, int y) =>
            objects.Add(new JsonObject { ["id"] = id, ["kind"] = kind, ["x"] = x, ["y"] = y });
    }

    /// <summary>The text of the answer goes back as it is, without the types of this program.</summary>
    [TestMethod]
    public async Task InitialStateOfAnAnswerIsAcceptedUnchanged()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var (source, summary) = await RecordAsync(scenario, "ExitReached", maxTurns: 200);
        var state = (await scenario.ReadAsync<JsonElement>($"/series/{source}/recordings/{summary.Episode}"))
            .GetProperty("body").GetProperty("initialState");
        scenario.Brain.Know(2, 3);

        var (status, body) = await scenario.PostSeriesAsync(
            $$"""{"episodes":3,"seed":2,"recording":{},"map":{{state.GetRawText()}}}""");

        Assert.AreEqual(HttpStatusCode.Created, status, body);
        var series = await scenario.WaitForStateAsync(JsonElement.Parse(body).GetProperty("id").GetInt64(), "Completed");
        Assert.AreEqual(new MapSourceDto("Json"), series.MapSource);
        Assert.AreEqual((10, 10, null), (series.Width, series.Height, series.BlockSharePercent));
        for (var number = 1; number <= 3; number++)
        {
            var played = await scenario.ReadAsync<JsonElement>($"/series/{series.Id}/recordings/{number}");
            Assert.IsTrue(JsonElement.DeepEquals(state, played.GetProperty("body").GetProperty("initialState")));
        }
    }

    /// <summary>
    /// Valid maps that the program never generates: they are accepted, their recordings are readable, and so are those of
    /// a series that starts from one of them.
    /// </summary>
    [TestMethod]
    [DataRow(false, DisplayName = "Unusual ids and order of the objects")]
    [DataRow(true, DisplayName = "The largest grid without a free cell")]
    public async Task RecordingsOnAnUnusualMapCanBeReadAndStartedFrom(bool full)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var map = full ? CreateFullMap() : new MapDto
        {
            Width = 5,
            Height = 4,
            Objects =
            [
                new MapObjectDto { Id = 900, Kind = "block", X = 4, Y = 3 },
                new MapObjectDto { Id = int.MaxValue, Kind = "exit", X = 4, Y = 0 },
                new MapObjectDto { Id = 7, Kind = "block", X = 1, Y = 1 },
                new MapObjectDto { Id = 500_000, Kind = "actor", X = 0, Y = 3 },
                new MapObjectDto { Id = 3, Kind = "block", X = 2, Y = 2 },
            ],
        };
        var series = await scenario.RunSeriesAsync(
            new StartSeriesDto { Episodes = 1, Seed = 1, Recording = Everything, Map = map });

        // The second and the third series start from a step of the one before.
        for (var generation = 1; ; generation++)
        {
            var played = await scenario.ReadAsync<RecordingDto>($"/series/{series.Id}/recordings/1");
            Assert.AreEqual((map.Width, map.Height), (played.Body.InitialState.Width, played.Body.InitialState.Height));
            Assert.AreSequenceEqual(map.Objects!, played.Body.InitialState.Objects!, $"Series {generation}");
            if (generation == 3)
            {
                break;
            }

            var step = played.Summary.Steps - 1;
            var objects = map.Objects!.ToArray();
            foreach (var change in played.Body.Steps.Take(step).SelectMany(item => item.Changes))
            {
                var index = Array.FindIndex(objects, item => item!.Id == change.Id);
                objects[index] = objects[index]! with { X = change.X, Y = change.Y };
            }

            map = map with { Objects = objects };
            series = await scenario.RunSeriesAsync(new StartSeriesDto
            {
                Episodes = 1,
                Seed = 1 + generation,
                Recording = Everything,
                StartFrom = new StartFromDto { SeriesId = series.Id, Episode = 1, Step = step },
            });
        }

        // As many objects as the API accepts. The actor is next to the exit.
        static MapDto CreateFullMap()
        {
            const int width = 150;
            const int height = 100;
            return new MapDto
            {
                Width = width,
                Height = height,
                Objects =
                [
                    .. Enumerable.Range(0, width * height).Select(cell => new MapObjectDto
                    {
                        Id = cell + 1,
                        Kind = cell switch { 0 => "actor", 1 => "exit", _ => "block" },
                        X = cell % width,
                        Y = cell / width,
                    }),
                ],
            };
        }
    }

    [TestMethod]
    public async Task SeriesKeepsItsMapWithoutItsSourceAndOverARestart()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var (source, summary) = await RecordAsync(scenario, "ExitReached", maxTurns: 200);
        const long seed = 500;
        scenario.Brain.Holds = key => key.SeriesSeed == seed && key.Number > 2;
        var id = (await scenario.StartSeriesAsync(new StartSeriesDto
        {
            Episodes = 5,
            Seed = seed,
            Threads = 1,
            Recording = Everything,
            StartFrom = new StartFromDto { SeriesId = source, Episode = summary.Episode, Step = 1 },
        })).Id;
        await scenario.Host.WaitForSeriesAsync(id, item => item.Done == 2, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{source}"));
        await scenario.RestartAsync();

        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        var series = await scenario.WaitForStateAsync(id, "Completed");

        Assert.AreEqual(new MapSourceDto("Recording", source, summary.Episode, 1), series.MapSource);
        Assert.AreEqual((5, 5), (series.Won + series.Lost, series.Recordings));
        var maps = new HashSet<string>();
        for (var number = 1; number <= 5; number++)
        {
            var played = await scenario.ReadAsync<JsonElement>($"/series/{id}/recordings/{number}");
            maps.Add(played.GetProperty("body").GetProperty("initialState").GetRawText());
        }

        Assert.HasCount(1, maps);
    }

    /// <summary>The unit tests hold each of the two back in the middle; here the database decides.</summary>
    [TestMethod]
    public async Task StartWhileTheSourceIsDeletedIsCompleteOrNotFound()
    {
        const int rounds = 20;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Know(1000, 2);
        var started = 0;
        for (var round = 0; round < rounds; round++)
        {
            var source = (await scenario.RunSeriesAsync(
                new StartSeriesDto { Episodes = 1, Seed = round, MaxTurns = 1, Recording = Everything })).Id;
            var path = round % 4 < 2 ? $"/{source}" : $"/{source}/recordings";
            var json = $$$"""{"episodes":2,"seed":1000,"startFrom":{"seriesId":{{{source}}},"episode":1,"step":0}}""";

            // Both requests are on their way at once, and each comes first in half of the rounds.
            var early = round % 2 == 0 ? scenario.SendAsync(HttpMethod.Delete, path) : null;
            var starting = scenario.PostSeriesAsync(json);
            var deleted = await (early ?? scenario.SendAsync(HttpMethod.Delete, path));
            var (status, body) = await starting;

            Assert.AreEqual(HttpStatusCode.NoContent, deleted);
            var newer = await scenario.QueryAsync($"SELECT id::text FROM simulation.series WHERE id > {source}");
            if (status == HttpStatusCode.Created)
            {
                started++;
                var series = await scenario.WaitForStateAsync(
                    long.Parse(newer.Single(), CultureInfo.InvariantCulture), "Completed");
                Assert.AreEqual(
                    (2, new MapSourceDto("Recording", source, 1, 0)), (series.Won + series.Lost, series.MapSource));
            }
            else
            {
                Assert.AreEqual(HttpStatusCode.NotFound, status, body);
                Assert.IsEmpty(newer);
            }
        }

        TestContext.WriteLine($"Started: {started} of {rounds}");
    }

    [TestMethod]
    public async Task SavedReadyMapOfVersion1RunsAndADamagedOneFailsOnlyItsSeries()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var fixture = SavedRows.ReadFixture("ready-map-v1.json");
        var incomplete = fixture.Replace("\"height\": 3,", "", StringComparison.Ordinal);
        Assert.AreNotEqual(fixture, incomplete);
        await scenario.BringToAsync("Running");
        long[] damaged = [await QueueAsync(3, fixture, seed: 2000), await QueueAsync(1, incomplete, seed: 2001)];
        var id = await QueueAsync(1, fixture, seed: 3000);

        scenario.Brain.Release();
        var series = await scenario.WaitForStateAsync(id, "Completed");

        Assert.AreEqual((4, 3, 3), (series.Width, series.Height, series.Recordings));
        for (var number = 1; number <= 3; number++)
        {
            var played = await scenario.ReadAsync<JsonElement>($"/series/{id}/recordings/{number}");
            Assert.IsTrue(JsonElement.DeepEquals(
                JsonElement.Parse(fixture), played.GetProperty("body").GetProperty("initialState")));
            Assert.AreEqual(3, played.GetProperty("summary").GetProperty("shortestPath").GetInt32());
        }

        foreach (var item in damaged)
        {
            var failed = await scenario.GetAsync(item);
            Assert.AreEqual(("Failed", "ReadyMapUnreadable", 0), (failed.State, failed.FailureReason, failed.Done));
        }

        Assert.IsFalse(scenario.Brain.Started.Any(key => key.SeriesSeed is 2000 or 2001));
        Assert.AreEqual(2, scenario.Events.Count(entry => entry.Level == LogEventLevel.Error));

        // Behind the running one. Its map in the database is replaced before its turn.
        async Task<long> QueueAsync(int version, string body, long seed)
        {
            var started = await scenario.StartSeriesAsync(new StartSeriesDto
            {
                Episodes = 3,
                Seed = seed,
                Recording = Everything,
                Map = JsonSerializer.Deserialize<MapDto>(fixture, JsonSerializerOptions.Web),
            });
            await scenario.ExecuteAsync(
                $"UPDATE simulation.ready_maps SET format_version = {version}, body = '{body}' WHERE series_id = {started.Id}");
            return started.Id;
        }
    }

    /// <summary>
    /// A completed series of 20 episodes, all recorded, and the first of them with this outcome and more than three steps.
    /// </summary>
    private static async Task<(long Id, RecordingSummaryDto Summary)> RecordAsync(
        SeriesScenario scenario, string outcome, int maxTurns)
    {
        var series = await scenario.RunSeriesAsync(
            new StartSeriesDto { Episodes = 20, Seed = 42, MaxTurns = maxTurns, Recording = Everything });
        var list = await scenario.ReadAsync<RecordingListDto>($"/series/{series.Id}/recordings");
        return (series.Id, list.Items.First(item => item.Outcome == outcome && item.Steps > 3));
    }
}
