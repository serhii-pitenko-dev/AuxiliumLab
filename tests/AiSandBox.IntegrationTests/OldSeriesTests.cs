using System.Globalization;
using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>A database of an earlier feature, migrated by the real runner and used by the real Host.</summary>
[TestClass]
[DoNotParallelize]
public sealed class OldSeriesTests
{
    private const long CompletedSeed = -7;
    private const long StoppedSeed = 11;
    private const long QueuedSeed = 12;

    /// <summary>Every column of feature 0007.</summary>
    private const string OldValues = """
        SELECT concat_ws(' ', id, seed, coalesce(requested_threads::text, '-'), coalesce(used_threads::text, '-'), state,
            queue_position, won, lost, failed, running_time, latest_run_episodes, latest_run_time, created,
            coalesce(first_started::text, '-'), coalesce(ended::text, '-'), coalesce(failure_reason::text, '-'),
            coalesce(last_error_code, '-'), actor_brain, actor_speed, episodes, max_turns, map_block_share_percent,
            map_height, map_width) FROM simulation.series
        UNION ALL
        SELECT concat_ws(' ', 'result', series_id, number, outcome, turns, steps, blocked_steps)
        FROM simulation.episode_results
        ORDER BY 1
        """;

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

    [TestMethod]
    public async Task SeriesOfFeature0007GoOnAfterTheMigration()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await PostgresServer.ExecuteAsync(
            database, SavedRows.ReadFixture("schema-0007.sql"), TestContext.CancellationToken);

        // Series 3 is completed, 5 is stopped after 4 of 10 episodes, 8 waits in the queue.
        await PostgresServer.ExecuteAsync(
            database,
            $"""
            INSERT INTO simulation.series (id, seed, requested_threads, used_threads, state, queue_position, won, lost, failed,
                running_time, latest_run_episodes, latest_run_time, created, first_started, ended, failure_reason,
                last_error_code, actor_brain, actor_speed, episodes, max_turns, map_block_share_percent, map_height, map_width)
            VALUES
                (3, {CompletedSeed}, NULL, 12, 5, 1, 1, 1, 1, '00:00:03.5', 3, '00:00:03.5', '2026-12-20 10:00:00+00',
                    '2026-12-20 10:00:01+00', '2026-12-20 10:00:05+00', NULL, 'Unexpected', 1, 4, 3, 50, 10, 8, 9),
                (5, {StoppedSeed}, 1, 1, 3, 2, 3, 1, 0, '00:00:07', 4, '00:00:07', '2026-12-20 11:00:00+00',
                    '2026-12-20 11:00:01+00', NULL, NULL, NULL, 1, 3, 10, 300, 20, 10, 10),
                (8, {QueuedSeed}, NULL, NULL, 1, 4, 0, 0, 0, '0', 0, '0', '2026-12-20 12:00:00+00',
                    NULL, NULL, NULL, NULL, 1, 3, 2, 200, 0, 5, 6);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, blocked_steps)
            VALUES (3, 1, 1, 2, 5, 1), (3, 3, 2, 50, 200, 30),
                (5, 1, 1, 10, 30, 2), (5, 2, 1, 1, 1, 0), (5, 4, 2, 300, 900, 100), (5, 6, 1, 4, 12, 3);
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 8);
            """,
            TestContext.CancellationToken);
        var before = await QueryAsync(OldValues);
        Assert.HasCount(3 + 6, before);

        var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);
        Assert.AreEqual((0, 2), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        Assert.AreSequenceEqual(before, await QueryAsync(OldValues));
        run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);
        Assert.AreEqual((0, 0), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        Assert.AreSequenceEqual(before, await QueryAsync(OldValues));

        // Host runs what waits in the queue at once.
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken);
        scenario.Brain.Know(StoppedSeed, 10);
        scenario.Brain.Know(QueuedSeed, 2);
        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
        var queued = await scenario.WaitForStateAsync(8, "Completed");
        Assert.AreEqual((QueuedSeed, 6, 5, 0), (queued.Seed, queued.Width, queued.Height, queued.BlockSharePercent));
        foreach (var (id, state) in new[] { (3, "Completed"), (5, "Stopped"), (8, "Completed") })
        {
            var series = await scenario.GetAsync(id);
            Assert.AreEqual(
                (state, new MapSourceDto("Generated"), null, 0),
                (series.State, series.MapSource, series.Recording, series.Recordings));
            var recordings = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings");
            Assert.AreEqual((0, null, null), (recordings.Total, recordings.Maximum, recordings.Matching));
        }

        // Old wins have every figure but the path.
        var old = await GetFiguresAsync(3);
        Assert.AreEqual(0.5, old.SuccessRate);
        Assert.AreEqual(new ValueSpreadDto(5, 5, 5, 5), old.WonSteps);
        Assert.IsNull(old.PathRatio);

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/5/resume"));
        var resumed = await scenario.WaitForStateAsync(5, "Completed");

        Assert.AreEqual((10, 0), (resumed.Won + resumed.Lost, resumed.Recordings));
        Assert.AreSequenceEqual(
            [3, 5, 7, 8, 9, 10],
            scenario.Brain.Started.Where(key => key.SeriesSeed == StoppedSeed).Select(key => key.Number));
        Assert.AreSequenceEqual(
            before.Where(row => row.StartsWith("result 5 ", StringComparison.Ordinal)),
            await QueryAsync(
                """
                SELECT concat_ws(' ', 'result', series_id, number, outcome, turns, steps, blocked_steps)
                FROM simulation.episode_results WHERE series_id = 5 AND shortest_path IS NULL ORDER BY 1
                """));
        var newWins = await QueryAsync(
            """
            SELECT concat_ws(' ', steps, shortest_path) FROM simulation.episode_results
            WHERE series_id = 5 AND outcome = 1 AND shortest_path IS NOT NULL
            """);

        // The seed is fixed, so there are always some.
        Assert.IsNotEmpty(newWins);
        var expected = newWins
            .Select(row => row.Split(' ').Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray())
            .Average(row => row[0] / row[1]);
        Assert.AreEqual(expected, (await GetFiguresAsync(5)).PathRatio!.Value, 1e-9);
        Assert.AreSequenceEqual(["0"], await QueryAsync("SELECT count(*)::text FROM simulation.recordings"));

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, TestContext.CancellationToken);

        async Task<SeriesFiguresDto> GetFiguresAsync(long id) =>
            (await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}")).Series.Single();
    }

    [TestMethod]
    public async Task SeriesOfFeature0008KeepTheirRecordingsAndHaveNoKey()
    {
        const string values = """
            SELECT to_jsonb(series)::text FROM (SELECT * FROM simulation.series) series
            UNION ALL SELECT to_jsonb(result)::text FROM simulation.episode_results result
            UNION ALL SELECT to_jsonb(map)::text FROM simulation.ready_maps map
            UNION ALL SELECT to_jsonb(recording)::text FROM simulation.recordings recording
            ORDER BY 1
            """;
        var newValues = values.Replace(
            "to_jsonb(series)::text", "(to_jsonb(series) - 'request_key')::text", StringComparison.Ordinal);
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await PostgresServer.ExecuteAsync(
            database, SavedRows.ReadFixture("schema-0008.sql"), TestContext.CancellationToken);

        // Series 2 is completed with two recordings; 6 has a ready map and is stopped after one recorded episode of three.
        var recording = SavedRows.ReadFixture("recording-v1.json");
        await PostgresServer.ExecuteAsync(
            database,
            $"""
            INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
                latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes,
                max_turns, map_block_share_percent, map_height, map_width, ready_map_height, ready_map_width,
                recording_maximum, recording_outcome)
            VALUES
                (2, {CompletedSeed}, 1, 5, 1, 2, 0, 0, '1 s', 2, '1 s', '2026-12-22 10:00:00+00', '2026-12-22 10:00:01+00',
                    '2026-12-22 10:00:05+00', 1, 3, 2, 50, 10, 3, 4, NULL, NULL, 100, 1),
                (6, {StoppedSeed}, 1, 3, 2, 1, 0, 0, '1 s', 1, '1 s', '2026-12-22 11:00:00+00', '2026-12-22 11:00:01+00',
                    NULL, 1, 3, 3, 50, NULL, NULL, NULL, 3, 4, 2, NULL);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, blocked_steps, shortest_path)
            VALUES (2, 1, 1, 4, 11, 1, 5), (2, 2, 1, 4, 11, 1, 5), (6, 1, 1, 4, 11, 1, 5);
            INSERT INTO simulation.ready_maps (series_id, format_version, body)
            VALUES (6, 1, '{SavedRows.ReadFixture("ready-map-v1.json")}');
            INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
            VALUES (2, 1, 1, '2026-12-22 10:00:02+00', '{recording}'), (2, 2, 1, '2026-12-22 10:00:03+00', '{recording}'),
                (6, 1, 1, '2026-12-22 11:00:02+00', '{recording}');
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 6);
            """,
            TestContext.CancellationToken);
        var before = await QueryAsync(values);
        Assert.HasCount(2 + 3 + 1 + 3, before);

        foreach (var applied in new[] { 1, 0 })
        {
            var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);
            Assert.AreEqual((0, applied), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
            Assert.AreSequenceEqual(before, await QueryAsync(newValues));
            Assert.AreSequenceEqual(
                ["2"], await QueryAsync("SELECT count(*)::text FROM simulation.series WHERE request_key IS NULL"));
            Assert.AreSequenceEqual(["Default"], await QueryAsync("SELECT name FROM simulation.presets"));
        }

        await using var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken);
        await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);

        // The old recordings can be viewed step by step.
        foreach (var path in new[] { "/series/2/recordings/1", "/series/2/recordings/2", "/series/6/recordings/1" })
        {
            var steps = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps");
            Assert.AreEqual((11, 11), (steps.Total, steps.Items.Count));
            Assert.AreEqual(new ObjectShiftDto(7, new PositionDto(2, 1), new PositionDto(3, 1)), steps.Items[^1].Changes.Single());
            var state = await scenario.ReadAsync<MapDto>($"{path}/state?step=11");
            Assert.AreEqual(new MapObjectDto { Id = 7, Kind = "actor", X = 3, Y = 1 }, state.Objects!.Single(item => item!.Id == 7));
        }

        // The stopped one goes on with its map.
        scenario.Brain.Know(StoppedSeed, 3);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/6/resume"));
        Assert.AreEqual((3, 2), await GetDoneAsync(6));

        // More series without a key, and one with it.
        for (var id = 7; id <= 9; id++)
        {
            Assert.AreEqual(id, (await scenario.StartSeriesAsync(1)).Id);
            Assert.AreEqual((1, 0), await GetDoneAsync(id));
        }

        scenario.Brain.Know(1, 1);
        var withKey = await scenario.PostAsync("/series", new StartSeriesDto { Episodes = 1, Seed = 1 }, "key-1");
        Assert.AreEqual(HttpStatusCode.Created, withKey.Status, withKey.Text);
        Assert.AreSequenceEqual(
            ["2 -", "6 -", "7 -", "8 -", "9 -", "10 key-1"],
            await QueryAsync("SELECT concat_ws(' ', id, coalesce(request_key, '-')) FROM simulation.series ORDER BY id"));

        // In the lists the old ones are series runs, like every other one without the key of a live run.
        var liveRun = await scenario.PostAsync("/live-runs", new StartLiveRunDto { Seed = 1, MaxTurns = 1 });
        Assert.AreEqual(HttpStatusCode.Created, liveRun.Status, liveRun.Text);
        var liveRunId = JsonSerializer.Deserialize<LiveRunStartedDto>(liveRun.Text, JsonSerializerOptions.Web)!.Id;
        await SeriesHost.WaitUntilAsync(
            async () => ((await scenario.ReadAsync<LiveRunDto>($"/live-runs/{liveRunId}")).State == "Completed", "It runs."),
            TestContext.CancellationToken);
        var savedLiveRun = await scenario.PostAsync($"/live-runs/{liveRunId}/save");
        Assert.AreEqual(HttpStatusCode.Created, savedLiveRun.Status, savedLiveRun.Text);
        Assert.AreEqual((1, 1), await GetDoneAsync(11));
        await AssertListAsync("origin=Series", 10, 9, 8, 7, 6, 2);
        await AssertListAsync("origin=LiveRun", 11);
        await AssertListAsync("origin=Series&unfinished=true");
        var figures = await scenario.ReadAsync<PagedListDto<SeriesFiguresDto>>("/statistics/series?take=30");
        Assert.AreEqual(7, figures.Total);
        Assert.AreSequenceEqual([11L, 10L, 9L, 8L, 7L, 6L, 2L], figures.Items.Select(item => item.Series.Id));

        // The first preset of the user does not get the id of the one that the migration has made.
        var preset = await scenario.PostAsync("/presets", new SavePresetDto { Name = "mine" });
        Assert.AreEqual(HttpStatusCode.Created, preset.Status, preset.Text);
        Assert.AreSequenceEqual(
            ["1 Default", "2 mine"], await QueryAsync("SELECT concat_ws(' ', id, name) FROM simulation.presets ORDER BY id"));

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, TestContext.CancellationToken);

        async Task AssertListAsync(string filter, params long[] expected)
        {
            var list = await scenario.ReadAsync<PagedListDto<SeriesDto>>($"/series?{filter}");
            Assert.AreSequenceEqual(expected, list.Items.Select(series => series.Id), filter);
            Assert.AreEqual(expected.Length, list.Total, filter);
        }

        async Task<(int Done, int Recordings)> GetDoneAsync(long id)
        {
            var series = await scenario.WaitForStateAsync(id, "Completed");
            return (series.Done, series.Recordings);
        }
    }
}
