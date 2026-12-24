using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>A database of an earlier feature, migrated by the real runner and used by the real Host.</summary>
[TestClass]
[DoNotParallelize]
public sealed class OldSeriesTests
{
    private const string Series = "SELECT to_jsonb(series)::text FROM (SELECT * FROM simulation.series) series";
    private const string Results = "SELECT to_jsonb(result)::text FROM simulation.episode_results result";
    private const string ReadyMaps = "SELECT to_jsonb(map)::text FROM simulation.ready_maps map";
    private const string Recordings = "SELECT to_jsonb(recording)::text FROM simulation.recordings recording";

    /// <summary>With xmin (the transaction that wrote the row), so a rewritten row differs too.</summary>
    private const string Presets = "SELECT concat_ws(' ', to_jsonb(preset), preset.xmin) FROM simulation.presets preset ORDER BY 1";

    /// <summary>What the presets had before the vision radius (feature 0009), which every one of them gets.</summary>
    private const string EarlierPresets =
        "SELECT (to_jsonb(preset) - 'vision_radius')::text FROM simulation.presets preset ORDER BY 1";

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

    /// <summary>
    /// They were played without diagonal moves (spec 0011, requirement 9). Series 1 is completed, 2 stopped, 3 interrupted
    /// and 4 waits in the queue.
    /// </summary>
    [TestMethod]
    [DataRow("0007", 4)]
    [DataRow("0008", 3)]
    [DataRow("0005", 2, DisplayName = "0005, the last one before the diagonal moves")]
    public async Task EarlierSeriesAreDeletedAndPresetsStay(string feature, int migrations)
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await ExecuteAsync(SavedRows.ReadFixture($"schema-{feature}.sql"));
        await ExecuteAsync(
            """
            INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
                latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes,
                max_turns, map_block_share_percent, map_height, map_width)
            VALUES
                (1, -7, 1, 5, 1, 2, 0, 0, '1 s', 2, '1 s', now(), now(), now(), 1, 3, 2, 50, 10, 3, 4),
                (2, 11, 1, 3, 2, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 1, 3, 3, 50, 10, 3, 4),
                (3, 12, 1, 4, 3, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 1, 3, 3, 50, 10, 3, 4),
                (4, 13, NULL, 1, 4, 0, 0, 0, '0', 0, '0', now(), NULL, NULL, 1, 3, 3, 50, 10, 3, 4);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, blocked_steps)
            VALUES (1, 1, 1, 4, 11, 1), (1, 2, 1, 4, 11, 1), (2, 1, 1, 4, 11, 1), (3, 1, 1, 4, 11, 1);
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 4);
            """);
        Assert.HasCount(4, await QueryAsync(Series));
        Assert.HasCount(4, await QueryAsync(Results));
        if (feature != "0007")
        {
            var recording = SavedRows.ReadFixture("recording-v1.json");
            await ExecuteAsync(
                $"""
                INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
                VALUES (1, 1, 1, now(), '{recording}'), (1, 2, 1, now(), '{recording}'), (3, 1, 1, now(), '{recording}');
                INSERT INTO simulation.ready_maps (series_id, format_version, body)
                VALUES (2, 1, '{SavedRows.ReadFixture("ready-map-v1.json")}');
                """);
            Assert.HasCount(3, await QueryAsync(Recordings));
            Assert.HasCount(1, await QueryAsync(ReadyMaps));
        }

        string[]? presets = null;
        if (feature == "0005")
        {
            await ExecuteAsync(
                """
                INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns,
                    map_block_share_percent, map_height, map_width)
                VALUES ('mine', 'MINE', 1, 5, 77, 33, 12, 34);
                """);
            presets = await QueryAsync(EarlierPresets);
            Assert.HasCount(2, presets);
        }

        var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual((0, migrations), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        foreach (var rows in new[] { Series, Results, ReadyMaps, Recordings })
        {
            Assert.IsEmpty(await QueryAsync(rows), rows);
        }

        if (presets is not null)
        {
            Assert.AreSequenceEqual(presets, await QueryAsync(EarlierPresets));
            Assert.AreSequenceEqual(
                ["5"], await QueryAsync("SELECT DISTINCT vision_radius::text FROM simulation.presets"));
        }

        // Host works with it, and what it saves from now on is not touched by another run.
        await using (var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken))
        {
            await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
            Assert.AreEqual(0, (await scenario.ReadAsync<PagedListDto<SeriesDto>>("/series")).Total);
            var series = await scenario.RunSeriesAsync(
                new StartSeriesDto { Episodes = 2, Seed = 1, Recording = new RecordingSettingsDto() });
            Assert.AreEqual((2, 2), (series.Done, series.Recordings));
        }

        string[] all = [Series, Results, ReadyMaps, Recordings, Presets];
        var before = new List<string[]>();
        foreach (var rows in all)
        {
            before.Add(await QueryAsync(rows));
        }

        run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual((0, 0), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        foreach (var (rows, expected) in all.Zip(before))
        {
            Assert.AreSequenceEqual(expected.Order(), (await QueryAsync(rows)).Order(), rows);
        }

        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, TestContext.CancellationToken);

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, TestContext.CancellationToken);
    }
}
