using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using Npgsql;

namespace AiSandBox.IntegrationTests;

/// <summary>The figures and the comparison of series, calculated by the real database and read through the API.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesFiguresTests
{
    private const double Tolerance = 1e-12;

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task EveryFigureEqualsTheOneCalculatedByHand()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        // Three wins, one of them from before feature 0008, and two lost ones that would distort steps, turns and path.
        var odd = await SavedRows.InsertSeriesAsync(
            scenario,
            [
                new(Won: true, Turns: 1, Steps: 2, Blocked: 1, ShortestPath: 1),
                new(Won: true, Turns: 4, Steps: 10, Blocked: 0, ShortestPath: 10),
                new(Won: true, Turns: 3, Steps: 9, Blocked: 2, ShortestPath: null),
                new(Won: false, Turns: 200, Steps: 600, Blocked: 5, ShortestPath: 6),
                new(Won: false, Turns: 200, Steps: 600, Blocked: 0, ShortestPath: 3),
            ],
            failed: 2);
        var figures = await GetFiguresAsync(scenario, odd);
        Assert.AreEqual((3, 2, 2, 7), (figures.Series.Won, figures.Series.Lost, figures.Series.Failed, figures.Series.Episodes));
        Assert.AreEqual(0.6, figures.SuccessRate!.Value, Tolerance);
        Assert.AreEqual(new LossCountDto("TurnLimitReached", 2), figures.Losses.Single(loss => loss.Outcome == "TurnLimitReached"));
        AssertSpread(7, 9, 2, 10, figures.WonSteps);
        AssertSpread(8 / 3.0, 3, 1, 4, figures.WonTurns);
        Assert.AreEqual(8 / 1221.0, figures.BlockedSteps.Value!.Value, Tolerance);
        Assert.AreEqual(1.5, figures.PathRatio!.Value, Tolerance);

        // Two wins: 1 of 2 and 0 of 8 steps blocked.
        figures = await GetFiguresAsync(scenario, await SavedRows.InsertSeriesAsync(
            scenario, [new(true, 1, 2, 1, 2), new(true, 2, 8, 0, 8)]));
        Assert.AreEqual(1.0, figures.SuccessRate);
        Assert.AreEqual(0, figures.Losses.Single(loss => loss.Outcome == "TurnLimitReached").Episodes);
        AssertSpread(5, 5, 2, 8, figures.WonSteps);
        AssertSpread(1.5, 1.5, 1, 2, figures.WonTurns);
        Assert.AreEqual(0.1, figures.BlockedSteps.Value!.Value, Tolerance);
        Assert.AreEqual(1.0, figures.PathRatio);

        // Four wins, in another order than that of their steps: the median is between 4 and 7.
        figures = await GetFiguresAsync(scenario, await SavedRows.InsertSeriesAsync(
            scenario, [new(true, 3, 9, 0, 3), new(true, 1, 3, 0, 2), new(true, 3, 7, 0, 2), new(true, 2, 4, 0, 4)]));
        AssertSpread(5.75, 5.5, 3, 9, figures.WonSteps);
        AssertSpread(2.25, 2.5, 1, 3, figures.WonTurns);
        Assert.AreEqual(0.0, figures.BlockedSteps.Value);
        Assert.AreEqual(2.25, figures.PathRatio!.Value, Tolerance);

        // No win has a shortest path, but the lost episode has one.
        figures = await GetFiguresAsync(scenario, await SavedRows.InsertSeriesAsync(
            scenario, [new(true, 1, 2, 1, null), new(false, 1, 3, 1, 2)]));
        Assert.IsNull(figures.PathRatio);
        Assert.AreEqual(0.5, figures.SuccessRate);
        AssertSpread(2, 2, 2, 2, figures.WonSteps);
        AssertSpread(1, 1, 1, 1, figures.WonTurns);
        Assert.AreEqual(0.4, figures.BlockedSteps.Value!.Value, Tolerance);
    }

    /// <summary>
    /// Spec 0021, AC-23: 2 old and 2 new caught episodes, one of the new ones by an enemy that the hero saw. 100 steps of enemies are
    /// old and 4 are new, of which another enemy blocked 1.
    /// </summary>
    [TestMethod]
    public async Task OldEpisodesAreInNoPartOfTheCollisions()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var id = await SavedRows.InsertSeriesAsync(scenario, []);
        await scenario.ExecuteAsync(
            $"""
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path)
            VALUES ({id}, 1, 3, 9, 10, 60, 5, 1), ({id}, 2, 3, 9, 10, 60, 0, 1);
            UPDATE simulation.series SET lost = 2, episodes = 2 WHERE id = {id};
            """);

        var old = await GetFiguresAsync(scenario, id);

        Assert.AreEqual((new CountedShareDto(5, 20), 0), (old.BlockedSteps, old.EpisodesWithCollisions));
        Assert.IsNull(old.WalkedIntoEnemy);
        Assert.IsNull(old.EnemiesInEachOthersWay);

        await scenario.ExecuteAsync(
            $"""
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path,
                walked_into_enemy, enemy_steps_blocked_by_enemy)
            VALUES ({id}, 3, 3, 9, 10, 12, 0, 1, true, 1), ({id}, 4, 3, 9, 10, 12, 0, 1, false, 0);
            UPDATE simulation.series SET lost = 4, episodes = 4 WHERE id = {id};
            """);

        var figures = await GetFiguresAsync(scenario, id);

        Assert.AreEqual((new CountedShareDto(5, 40), 2), (figures.BlockedSteps, figures.EpisodesWithCollisions));
        Assert.AreEqual(
            (new CountedShareDto(1, 2), new CountedShareDto(1, 4)), (figures.WalkedIntoEnemy, figures.EnemiesInEachOthersWay));
    }

    /// <summary>
    /// Spec 0021, AC-56: 7 episodes in 123,456 microseconds, one lost and two failed, in every answer with a series. Then a stopped
    /// one of 3 episodes that is resumed: the time and the episodes of both runs, and the threads of the second.
    /// </summary>
    [TestMethod]
    public async Task TimePerEpisodeIsThatOfTheSavedTimeAndAllEpisodes()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        ResultRow won = new(true, 1, 2, 0, 1);
        var id = await SavedRows.InsertSeriesAsync(scenario, [won, won, won, won, new(false, 1, 2, 0, 1)], failed: 2);
        await scenario.ExecuteAsync(
            $"UPDATE simulation.series SET running_time = '0.123456 s', used_threads = 12, requested_threads = 30 WHERE id = {id}");

        foreach (var series in new[]
        {
            await scenario.GetAsync(id),
            (await GetFiguresAsync(scenario, id)).Series,
            (await scenario.ReadAsync<PagedListDto<SeriesFiguresDto>>("/statistics/series")).Items.Single().Series,
        })
        {
            Assert.AreEqual((0L, 12, 7), (series.RunningSeconds, series.UsedThreads, series.Done));
            Assert.AreEqual(0.123456 / 7, series.SecondsPerEpisode!.Value, Tolerance);
        }

        const long seed = 4711;
        scenario.Brain.Know(seed, 5);
        var stopped = await SavedRows.InsertSeriesAsync(scenario, [won, won, won], state: 3, left: 2, seed: seed);
        await scenario.ExecuteAsync(
            $"UPDATE simulation.series SET running_time = '100.000001 s', used_threads = 7 WHERE id = {stopped}");
        Assert.AreEqual(100.000001 / 3, (await scenario.GetAsync(stopped)).SecondsPerEpisode!.Value, Tolerance);

        using var body = System.Net.Http.Json.JsonContent.Create(new { threads = 2 });
        Assert.AreEqual(
            (HttpStatusCode.NoContent, null), await scenario.SendForCodeAsync(HttpMethod.Post, $"/{stopped}/resume", body));
        var resumed = await scenario.WaitForStateAsync(stopped, "Completed");

        var microseconds = long.Parse(
            (await scenario.QueryAsync(
                $"SELECT (extract(epoch FROM running_time) * 1000000)::bigint::text FROM simulation.series WHERE id = {stopped}")).Single(),
            System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsGreaterThan(100_000_001, microseconds);
        Assert.AreEqual((2, 5), (resumed.UsedThreads, resumed.Done));
        Assert.AreEqual(microseconds / 5e6, resumed.SecondsPerEpisode!.Value, Tolerance);

        var none = await SavedRows.InsertSeriesAsync(scenario, [], state: 3, left: 5);
        Assert.IsNull((await scenario.GetAsync(none)).SecondsPerEpisode);
    }

    /// <summary>The largest values of one episode, often enough for sums above 32 bits.</summary>
    [TestMethod]
    public async Task SumsAbove32BitsAreExact()
    {
        const int each = 50_000;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var id = await SavedRows.InsertSeriesAsync(scenario, []);
        await scenario.ExecuteAsync(
            $"""
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path)
            SELECT {id}, number, 1 + number % 2, 10000, 100000, 100000, 75000, 1 FROM generate_series(1, {2 * each}) number;
            UPDATE simulation.series SET won = {each}, lost = {each}, episodes = {2 * each} WHERE id = {id};
            """);

        var figures = await GetFiguresAsync(scenario, id);

        Assert.AreEqual(0.5, figures.SuccessRate);
        AssertSpread(100_000, 100_000, 100_000, 100_000, figures.WonSteps);
        AssertSpread(10_000, 10_000, 10_000, 10_000, figures.WonTurns);
        Assert.AreEqual(0.75, figures.BlockedSteps.Value!.Value, Tolerance);
        Assert.AreEqual(100_000, figures.PathRatio!.Value, Tolerance);
    }

    [TestMethod]
    public async Task FiguresWithoutEpisodesAreNull()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var none = await SavedRows.InsertSeriesAsync(scenario, [], state: 3, left: 5);
        var lost = await SavedRows.InsertSeriesAsync(scenario, [new(false, 2, 6, 3, 4), new(false, 2, 6, 0, 4)]);
        var failed = await SavedRows.InsertSeriesAsync(scenario, [], state: 6, failed: 2);

        foreach (var (id, failures) in new[] { (none, 0), (failed, 2) })
        {
            var empty = await GetFiguresAsync(scenario, id);
            Assert.AreEqual((0, 0, failures), (empty.Series.Won, empty.Series.Lost, empty.Series.Failed));
            Assert.AreEqual(0, empty.Losses.Single(loss => loss.Outcome == "TurnLimitReached").Episodes);
            Assert.IsNull(empty.SuccessRate);
            Assert.IsNull(empty.WonSteps);
            Assert.IsNull(empty.WonTurns);
            Assert.IsNull(empty.BlockedSteps.Value);
            Assert.IsNull(empty.PathRatio);
        }

        var figures = await GetFiguresAsync(scenario, lost);
        Assert.AreEqual(0.0, figures.SuccessRate);
        Assert.AreEqual(2, figures.Losses.Single(loss => loss.Outcome == "TurnLimitReached").Episodes);
        Assert.IsNull(figures.WonSteps);
        Assert.IsNull(figures.WonTurns);
        Assert.AreEqual(0.25, figures.BlockedSteps.Value);
        Assert.IsNull(figures.PathRatio);
    }

    /// <summary>35 completed series, every fifth of them a saved live run, and one in each other state between them.</summary>
    [TestMethod]
    public async Task PageOfFiguresHasTheCompletedSeriesWithTheFiguresOfTheComparison()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var completed = new List<long>();

        // Interrupted, which holds the queue, then Queued, Running, Stopped and Failed.
        var others = new Queue<int>([4, 1, 2, 3, 6]);
        for (var number = 1; number <= 35; number++)
        {
            if (number % 7 == 1)
            {
                await SavedRows.InsertSeriesAsync(scenario, [new(true, 1, 1, 0, 1)], state: others.Dequeue(), left: 1);
            }

            ResultRow[] results =
            [
                new(true, number, 3 * number, number % 3, number), new(true, 2, 5, 1, 4), new(number % 2 == 0, 50, 150, 7, 3),
            ];
            completed.Insert(0, await SavedRows.InsertSeriesAsync(scenario, number == 20 ? [] : results, failed: number % 4));
            if (number % 5 == 0)
            {
                await scenario.ExecuteAsync(
                    $"UPDATE simulation.series SET request_key = 'live:{Guid.NewGuid()}' WHERE id = {completed[0]}");
            }
        }

        Assert.IsEmpty(others);
        var expected = new List<string>();
        foreach (var ids in completed.Chunk(10))
        {
            var query = string.Join('&', ids.Select(id => $"seriesId={id}"));
            expected.AddRange((await scenario.ReadAsync<JsonElement>($"/statistics?{query}")).GetProperty("series")
                .EnumerateArray().Select(figures => figures.GetRawText()));
        }

        Assert.HasCount(35, expected.Distinct().ToArray());
        foreach (var (page, skip, take) in new[]
        {
            ("", 0, 20), ("?take=30", 0, 30), ("?skip=30&take=30", 30, 30), ("?skip=3&take=1", 3, 1), ("?take=100", 0, 100),
            ("?skip=35&take=30", 35, 30),
        })
        {
            var answer = await scenario.ReadAsync<JsonElement>($"/statistics/series{page}");
            Assert.AreEqual(35, answer.GetProperty("total").GetInt32(), page);
            Assert.AreSequenceEqual(
                expected.Skip(skip).Take(take),
                answer.GetProperty("items").EnumerateArray().Select(figures => figures.GetRawText()),
                page);
        }

        foreach (var page in new[] { "take=0", "take=101", "take=-1", "skip=-1", "take=x" })
        {
            using var answer = await scenario.Host.Client.GetAsync(
                $"/api/statistics/series?{page}", TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode, page);
            Assert.Contains(
                "\"code\":\"ValidationFailed\"", await answer.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }

        // One that is cancelled is gone from the page and from the total.
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{completed[1]}"));
        var after = await scenario.ReadAsync<PagedListDto<SeriesFiguresDto>>("/statistics/series?take=2");
        Assert.AreEqual(34, after.Total);
        Assert.AreSequenceEqual([completed[0], completed[2]], after.Items.Select(figures => figures.Series.Id));
    }

    /// <summary>
    /// The query has read the series and waits for the lock on the ready maps, its second statement. Meanwhile the run
    /// saves the rest and completes the series.
    /// </summary>
    [TestMethod]
    public async Task RunThatEndsBetweenTheStatementsIsNotSeen()
    {
        const int episodes = 20;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync("Running");
        var before = await GetFiguresAsync(scenario, series.Id);
        Assert.AreEqual(("Running", SeriesScenario.SavedResults), (before.Series.State, before.Series.Done));

        SeriesFiguresDto during;
        await using (var gate = await TableLock.TakeAsync(scenario.Database, "ready_maps", TestContext.CancellationToken))
        {
            var reading = GetFiguresAsync(scenario, series.Id);
            await scenario.WaitForBlockedAsync("ready_maps");
            scenario.Brain.Release();
            await SeriesHost.WaitUntilAsync(
                async () => ((await scenario.QueryAsync($"SELECT state::text FROM simulation.series WHERE id = {series.Id}"))
                    .Single() == "5", "The series is not completed."),
                TestContext.CancellationToken);
            Assert.HasCount(episodes, await scenario.GetSavedNumbersAsync(series.Id));
            Assert.IsFalse(reading.IsCompleted);
            await gate.CommitAsync(TestContext.CancellationToken);
            during = await reading;
        }

        AssertSameMoment(before, during);
        var after = await GetFiguresAsync(scenario, series.Id);
        Assert.AreEqual(("Completed", episodes), (after.Series.State, after.Series.Done));
        Assert.AreEqual(after.Series.Lost, after.Losses.Single(loss => loss.Outcome == "TurnLimitReached").Episodes);
    }

    /// <summary>
    /// The query has read the series and its map and waits for the lock on the results, its last statement. The transaction
    /// that holds the lock saves a batch and commits.
    /// </summary>
    [TestMethod]
    public async Task BatchThatIsCommittedBeforeTheLastStatementIsNotSeen()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync("Running");
        var before = await GetFiguresAsync(scenario, series.Id);

        SeriesFiguresDto during;
        await using (var gate = await TableLock.TakeAsync(
            scenario.Database, "episode_results", TestContext.CancellationToken))
        {
            var reading = GetFiguresAsync(scenario, series.Id);
            await scenario.WaitForBlockedAsync("percentile_cont");
            await gate.ExecuteAsync(
                SavedRows.GetInsertResults(series.Id, 18, [new(true, 9, 27, 9, 1), new(false, 200, 600, 0, 1)])
                    + $"; UPDATE simulation.series SET won = won + 1, lost = lost + 1 WHERE id = {series.Id}",
                TestContext.CancellationToken);
            Assert.IsFalse(reading.IsCompleted);
            await gate.CommitAsync(TestContext.CancellationToken);
            during = await reading;
        }

        AssertSameMoment(before, during);
        var after = await GetFiguresAsync(scenario, series.Id);
        Assert.AreEqual(
            (before.Series.Won + 1, before.Series.Lost + 1), (after.Series.Won, after.Series.Lost));
        Assert.AreEqual(after.Series.Lost, after.Losses.Single(loss => loss.Outcome == "TurnLimitReached").Episodes);
        Assert.AreNotEqual(before.BlockedSteps.Value, after.BlockedSteps.Value);
    }

    [TestMethod]
    public async Task GeneratedMapsAreComparedBySettingsAndSeed()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var dto = new StartSeriesDto { Episodes = 2, Seed = 7, MaxTurns = 2, Threads = 1 };
        var one = (await scenario.RunSeriesAsync(dto)).Id;
        var equal = (await scenario.RunSeriesAsync(dto)).Id;
        var otherBrain = (await scenario.RunSeriesAsync(dto)).Id;
        await scenario.ExecuteAsync($"UPDATE simulation.series SET actor_brain = 2 WHERE id = {otherBrain}");
        var otherRun = (await scenario.RunSeriesAsync(
            dto with { Threads = 3, Recording = new RecordingSettingsDto { Maximum = 1 } })).Id;

        Assert.IsTrue(await AreSameAsync(scenario, one));
        Assert.IsTrue(await AreSameAsync(scenario, one, equal));
        Assert.IsTrue(await AreSameAsync(scenario, one, otherBrain));
        Assert.IsTrue(await AreSameAsync(scenario, one, equal, otherRun, otherBrain));
        foreach (var other in new[]
        {
            dto with { Seed = 8 }, dto with { Episodes = 3 }, dto with { MaxTurns = 3 }, dto with { ActorSpeed = 2 },
            dto with { Width = 9 }, dto with { Height = 9 }, dto with { BlockSharePercent = 19 },
        })
        {
            var id = (await scenario.RunSeriesAsync(other)).Id;
            Assert.IsFalse(await AreSameAsync(scenario, one, id), other.ToString());
            Assert.IsFalse(await AreSameAsync(scenario, id, equal, one), other.ToString());
            Assert.IsFalse(await AreSameAsync(scenario, one, equal, id), other.ToString());
        }

        var comparison = await scenario.ReadAsync<SeriesComparisonDto>(
            $"/statistics?seriesId={otherRun}&seriesId={one}&seriesId={otherBrain}&seriesId={equal}");
        Assert.AreSequenceEqual(
            [otherRun, one, otherBrain, equal], comparison.Series.Select(figures => figures.Series.Id));
    }

    [TestMethod]
    public async Task ReadyMapsAreComparedByTheirObjects()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var source = await scenario.RunSeriesAsync(
            new StartSeriesDto { Episodes = 1, Seed = 7, MaxTurns = 2, Recording = new RecordingSettingsDto() });
        var dto = new StartSeriesDto { Episodes = 1, MaxTurns = 2 };
        var map = (await scenario.ReadAsync<RecordingDto>($"/series/{source.Id}/recordings/1")).Body.InitialState;
        var fromStep = (await scenario.RunSeriesAsync(dto with
        {
            Seed = 1,
            StartFrom = new StartFromDto { SeriesId = source.Id, Episode = 1, Step = 0 },
        })).Id;
        var fromJson = (await scenario.RunSeriesAsync(
            dto with { Seed = 2, Map = map with { Objects = [.. map.Objects!.Reverse()] } })).Id;
        var otherId = (await scenario.RunSeriesAsync(dto with
        {
            Seed = 1,
            Map = map with { Objects = [.. map.Objects!.Select(item => item!.Kind == "actor" ? item with { Id = 1000 } : item)] },
        })).Id;

        Assert.IsTrue(await AreSameAsync(scenario, fromStep, fromJson));
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{source.Id}"));
        Assert.IsTrue(await AreSameAsync(scenario, fromStep, fromJson));
        Assert.IsTrue(await AreSameAsync(scenario, fromStep));
        Assert.IsFalse(await AreSameAsync(scenario, fromStep, otherId));
        Assert.IsFalse(await AreSameAsync(scenario, fromJson, fromStep, otherId));

        // The same episode as the source, but generated.
        var generated = (await scenario.RunSeriesAsync(dto with { Seed = 7 })).Id;
        Assert.IsFalse(await AreSameAsync(scenario, generated, fromStep));
    }

    /// <summary>
    /// Spec 0019, AC-16: 27 generated maps between three ready ones. Two of these are equal, though their objects have another order;
    /// in the third one the block is somewhere else.
    /// </summary>
    [TestMethod]
    public async Task ThirtySeriesAreReadTogetherAndKnowTheirEqualReadyMaps()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        const string actor = """{"id":1,"kind":"actor","x":0,"y":0}""";
        const string exit = """{"id":2,"kind":"exit","x":2,"y":0}""";
        scenario.Brain.Know(1, 1);
        var ready = new List<long>();
        var ids = new List<long>();
        foreach (var objects in new[]
        {
            $$"""{{actor}},{{exit}},{"id":3,"kind":"block","x":1,"y":1}""",
            $$"""{{actor}},{{exit}},{"id":3,"kind":"block","x":2,"y":1}""",
            $$"""{"id":3,"kind":"block","x":1,"y":1},{{exit}},{{actor}}""",
        })
        {
            var (status, body) = await scenario.PostSeriesAsync(
                $$$"""{"episodes":1,"seed":1,"map":{"width":3,"height":2,"objects":[{{{objects}}}]}}""");
            Assert.AreEqual(HttpStatusCode.Created, status, body);
            ready.Add(JsonElement.Parse(body).GetProperty("id").GetInt64());
            await scenario.WaitForStateAsync(ready[^1], "Completed");
            ids.Add(ready[^1]);
            for (var number = 1; number <= 9; number++)
            {
                ids.Add(await SavedRows.InsertSeriesAsync(scenario, [new(true, 1, number, 0, 1), new(false, 1, 1, 0, 1)]));
            }
        }

        ids.Reverse();
        var comparison = await scenario.ReadAsync<SeriesComparisonDto>(GetPath(ids));

        Assert.AreSequenceEqual(ids, comparison.Series.Select(figures => figures.Series.Id));
        Assert.AreSequenceEqual(
            [$"{ready[2]} {ready[0]}", $"{ready[1]}"], comparison.ReadyMapGroups.Select(group => string.Join(' ', group)));
        Assert.HasCount(27, comparison.Series.Where(figures => figures.SuccessRate == 0.5 && figures.WonSteps is not null).ToList());
        Assert.IsFalse(comparison.SameConditions);
        Assert.IsTrue((await scenario.ReadAsync<SeriesComparisonDto>(GetPath([ready[0], ready[2]]))).SameConditions);

        ids.Add(await SavedRows.InsertSeriesAsync(scenario, [new(true, 1, 1, 0, 1)]));
        using var answer = await scenario.Host.Client.GetAsync($"/api{GetPath(ids)}", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Contains("\"seriesId\"", await answer.Content.ReadAsStringAsync(TestContext.CancellationToken));

        static string GetPath(IEnumerable<long> ids) => $"/statistics?{string.Join('&', ids.Select(id => $"seriesId={id}"))}";
    }

    private static void AssertSpread(double average, double median, int min, int max, ValueSpreadDto? actual)
    {
        Assert.IsNotNull(actual);
        Assert.AreEqual(average, actual.Average, Tolerance);
        Assert.AreEqual((median, min, max), (actual.Median, actual.Min, actual.Max));
    }

    private static void AssertSameMoment(SeriesFiguresDto expected, SeriesFiguresDto actual)
    {
        Assert.AreEqual(
            (expected.Series.State, expected.Series.Won, expected.Series.Lost, expected.Series.Failed, expected.Series.Done),
            (actual.Series.State, actual.Series.Won, actual.Series.Lost, actual.Series.Failed, actual.Series.Done));
        Assert.AreSequenceEqual(expected.Losses, actual.Losses);
        Assert.AreEqual(expected with { Series = actual.Series, Losses = actual.Losses }, actual);
    }

    private static async Task<SeriesFiguresDto> GetFiguresAsync(SeriesScenario scenario, long id) =>
        (await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}")).Series.Single();

    private static async Task<bool> AreSameAsync(SeriesScenario scenario, params long[] ids) =>
        (await scenario.ReadAsync<SeriesComparisonDto>(
            $"/statistics?{string.Join('&', ids.Select(id => $"seriesId={id}"))}")).SameConditions;

    /// <summary>A transaction of the test that has a table of the schema simulation for itself.</summary>
    private sealed class TableLock(NpgsqlConnection connection, NpgsqlTransaction transaction) : IAsyncDisposable
    {
        public static async Task<TableLock> TakeAsync(string database, string table, CancellationToken cancellationToken)
        {
            var connection = new NpgsqlConnection(database);
            await connection.OpenAsync(cancellationToken);
            var gate = new TableLock(connection, await connection.BeginTransactionAsync(cancellationToken));
            await gate.ExecuteAsync($"LOCK TABLE simulation.{table} IN ACCESS EXCLUSIVE MODE", cancellationToken);
            return gate;
        }

        public async Task ExecuteAsync(string sql, CancellationToken cancellationToken)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
