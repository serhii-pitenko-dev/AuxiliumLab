using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>A database of an earlier feature, migrated by the real runner and used by the real Host.</summary>
[TestClass]
[DoNotParallelize]
public sealed class OldSeriesTests
{
    private const string Series = "SELECT to_jsonb(series)::text FROM (SELECT * FROM simulation.series) series";

    /// <summary>The settings of the enemies (feature 0014).</summary>
    private const string EnemyColumns =
        "enemy_way,enemy_value,map_enemy_count,map_enemy_distance,ready_map_enemy_count,enemy_speed,enemy_vision_radius,enemy_brain,"
        + "enemy_model_id,deleted_enemy_model_name";

    /// <summary>
    /// What the series had before the vision radius (feature 0009), the trained models (feature 0013) and the enemies.
    /// </summary>
    private const string EarlierSeries =
        "SELECT (to_jsonb(series) - '{vision_radius,model_id,deleted_model_name," + EnemyColumns + "," + SavedRows.ProbabilitiesOfSeries + "}'::text[])::text "
        + "FROM simulation.series series ORDER BY series.id";

    private const string Results = "SELECT to_jsonb(result)::text FROM simulation.episode_results result";

    /// <summary>What the results had before the enemies.</summary>
    private const string EarlierResults =
        "SELECT (to_jsonb(result) - '{all_steps,caught_by," + SavedRows.CollisionsOfResults + "}'::text[])::text FROM simulation.episode_results result";

    /// <summary>What the migration of the enemies has set in every series, preset and result.</summary>
    private const string EnemyValues =
        """
        SELECT concat_ws(' ', 'series', map_enemy_count, map_enemy_distance, coalesce(ready_map_enemy_count::text, '-'),
            enemy_speed, enemy_vision_radius, enemy_brain) FROM simulation.series
        UNION SELECT concat_ws(' ', 'preset', map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain)
            FROM simulation.presets
        UNION SELECT concat_ws(' ', 'result', all_steps = steps, coalesce(caught_by::text, '-')) FROM simulation.episode_results
        ORDER BY 1
        """;

    private const string ReadyMaps = "SELECT to_jsonb(map)::text FROM simulation.ready_maps map";
    private const string Recordings = "SELECT to_jsonb(recording)::text FROM simulation.recordings recording";

    /// <summary>With xmin (the transaction that wrote the row), so a rewritten row differs too.</summary>
    private const string Presets = "SELECT concat_ws(' ', to_jsonb(preset), preset.xmin) FROM simulation.presets preset ORDER BY 1";

    /// <summary>What the presets had before the same features.</summary>
    private const string EarlierPresets =
        "SELECT (to_jsonb(preset) - '{vision_radius,model_id," + EnemyColumns + "}'::text[])::text FROM simulation.presets preset ORDER BY 1";

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// The actors of the series before the vision radius saw the whole map (spec 0009, requirement 8). The user has deleted
    /// the preset Default. Series 1 is completed and has a recording, 2 is stopped.
    /// </summary>
    [TestMethod]
    public async Task SeriesBeforeTheVisionRadiusSawTheWholeMapAndPresetsGetTheDefault()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await ExecuteAsync(SavedRows.ReadFixture("schema-0011.sql"));
        await ExecuteAsync(
            $"""
            INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
                latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes,
                max_turns, map_block_share_percent, map_height, map_width, recording_maximum)
            VALUES
                (1, -7, 1, 5, 1, 1, 0, 0, '1 s', 1, '1 s', now(), now(), now(), 1, 3, 1, 50, 10, 3, 4, 100),
                (2, 11, 1, 3, 2, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 1, 3, 3, 50, 10, 3, 4, NULL);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, blocked_steps, shortest_path)
            VALUES (1, 1, 1, 4, 11, 1, 3), (2, 1, 1, 4, 11, 1, 3);
            INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
            VALUES (1, 1, 2, now(), '{SavedRows.ReadFixture("recording-v2.json")}');
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 2);
            DELETE FROM simulation.presets;
            INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns,
                map_block_share_percent, map_height, map_width)
            VALUES ('mine', 'MINE', 1, 5, 77, 33, 12, 34), ('other', 'OTHER', 1, 1, 7, 0, 2, 3);
            """);
        var presets = await QueryAsync(EarlierPresets);
        var series = await QueryAsync(EarlierSeries);
        string[] others = [EarlierResults, Recordings];
        var before = new List<string[]>();
        foreach (var rows in others)
        {
            before.Add(await QueryAsync(rows));
        }

        var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual((0, 12), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        Assert.AreSequenceEqual(presets, await QueryAsync(EarlierPresets));
        Assert.AreSequenceEqual(series, await QueryAsync(EarlierSeries));
        foreach (var (rows, expected) in others.Zip(before))
        {
            Assert.AreSequenceEqual(expected, await QueryAsync(rows));
        }

        Assert.AreSequenceEqual(["preset 0 5 2 5 4", "result t -", "series 0 5 - 2 5 4"], await QueryAsync(EnemyValues));

        // Spec 0023, requirement 20: off in a series that records, and nothing in the other one.
        Assert.AreSequenceEqual(
            ["1 false", "2 -"],
            await QueryAsync(
                "SELECT concat_ws(' ', id, coalesce(recording_with_probabilities::text, '-')) FROM simulation.series ORDER BY id"));

        // The database has no value of its own that could take the place of one of the program.
        Assert.AreSequenceEqual(
            [
                "episode_results all_steps NO -", "episode_results caught_by YES -", "episode_results enemy_steps_blocked_by_enemy YES -",
                "episode_results walked_into_enemy YES -",
                "presets enemy_brain NO -", "presets enemy_model_id YES -", "presets enemy_speed NO -",
                "presets enemy_value NO -", "presets enemy_vision_radius NO -", "presets enemy_way NO -",
                "presets map_enemy_count NO -", "presets map_enemy_distance NO -",
                "series deleted_enemy_model_name YES -",
                "series enemy_brain NO -", "series enemy_model_id YES -", "series enemy_speed NO -",
                "series enemy_value YES -", "series enemy_vision_radius NO -", "series enemy_way YES -",
                "series map_enemy_count YES -", "series map_enemy_distance YES -", "series ready_map_enemy_count YES -",
            ],
            await QueryAsync(
                """
                SELECT concat_ws(' ', table_name, column_name, is_nullable, coalesce(column_default, '-'))
                FROM information_schema.columns
                WHERE table_schema = 'simulation' AND table_name IN ('series', 'presets', 'episode_results')
                    AND (column_name LIKE '%enemy%' OR column_name IN ('all_steps', 'caught_by'))
                ORDER BY table_name COLLATE "C", column_name COLLATE "C"
                """));
        Assert.AreSequenceEqual(
            ["presets NO -", "series NO -", "trainings NO -"],
            await QueryAsync(
                """
                SELECT concat_ws(' ', table_name, is_nullable, coalesce(column_default, '-')) FROM information_schema.columns
                WHERE table_schema = 'simulation' AND column_name = 'vision_radius' ORDER BY 1
                """));

        await using (var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken))
        {
            await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
            Assert.AreSequenceEqual(
                [("mine", 5), ("other", 5)],
                (await scenario.ReadAsync<PresetDto[]>("/presets")).Select(preset => (preset.Name, preset.VisionRadius)));
            Assert.AreEqual(("Completed", -1), await GetAsync(1));
            Assert.AreEqual(("Stopped", -1), await GetAsync(2));
            Assert.AreEqual(
                new RecordingSettingsDto { Maximum = 100, WithProbabilities = false }, (await scenario.GetAsync(1)).Recording);
            Assert.IsNull((await scenario.GetAsync(2)).Recording);

            const string recording = "/series/1/recordings/1";
            var steps = (await scenario.ReadAsync<JsonElement>($"{recording}/steps")).GetProperty("items").EnumerateArray().ToArray();
            Assert.IsNotEmpty(steps);
            Assert.IsTrue(steps.All(step => step.GetProperty("visible").ValueKind == JsonValueKind.Null));
            foreach (var step in new[] { 0, steps.Length })
            {
                var state = await scenario.ReadAsync<JsonElement>($"{recording}/state?step={step}");
                Assert.AreEqual(JsonValueKind.Null, state.GetProperty("visible").ValueKind);
            }

            // It goes on with what its first episode had.
            scenario.Brain.Know(11, 3);
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/2/resume"));
            Assert.AreEqual(-1, (await scenario.WaitForStateAsync(2, "Completed")).VisionRadius);
            Assert.AreEqual(5, (await scenario.RunSeriesAsync(new StartSeriesDto { Episodes = 1, Seed = 1 })).VisionRadius);

            async Task<(string State, int VisionRadius)> GetAsync(long id)
            {
                var found = await scenario.GetAsync(id);
                return (found.State, found.VisionRadius);
            }
        }

        string[] all = [Series, Results, Recordings, Presets];
        var after = new List<string[]>();
        foreach (var rows in all)
        {
            after.Add(await QueryAsync(rows));
        }

        run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual((0, 0), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        foreach (var (rows, expected) in all.Zip(after))
        {
            Assert.AreSequenceEqual(expected.Order(), (await QueryAsync(rows)).Order(), rows);
        }

        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, TestContext.CancellationToken);

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, TestContext.CancellationToken);
    }

    /// <summary>
    /// The last version before the trainings (spec 0013). Series 1 is completed, 2 stopped, 3 failed, 4 interrupted; 5 and 6
    /// wait, 6 before 5.
    /// </summary>
    [TestMethod]
    public async Task SeriesAndPresetsBeforeTheTrainingsStayAndGoOn()
    {
        var database = await server.CreateDatabaseAsync(TestContext.CancellationToken);
        await ExecuteAsync(SavedRows.ReadFixture("schema-0012.sql"));
        await ExecuteAsync(
            """
            INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
                latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes,
                max_turns, map_block_share_percent, map_height, map_width, vision_radius, failure_reason, request_key)
            VALUES
                (1, -7, 1, 5, 1, 1, 0, 0, '1 s', 1, '1 s', now(), now(), now(), 2, 3, 1, 50, 10, 3, 4, 0, NULL, 'key'),
                (2, 11, 1, 3, 2, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 1, 3, 3, 50, 10, 3, 4, -1, NULL, NULL),
                (3, 12, 1, 6, 3, 1, 0, 0, '1 s', 1, '1 s', now(), now(), now(), 1, 3, 3, 50, 10, 3, 4, 7, 1, NULL),
                (4, 13, 1, 4, 4, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 1, 3, 3, 50, 10, 3, 4, 5, NULL, NULL),
                (5, 14, NULL, 1, 6, 0, 0, 0, '0', 0, '0', now(), NULL, NULL, 1, 3, 2, 50, 10, 3, 4, 5, NULL, NULL),
                (6, 15, NULL, 1, 5, 0, 0, 0, '0', 0, '0', now(), NULL, NULL, 1, 3, 2, 50, 10, 3, 4, 5, NULL, NULL);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, blocked_steps, shortest_path)
            VALUES (1, 1, 1, 4, 11, 1, 3), (2, 1, 1, 4, 11, 1, 3), (3, 1, 1, 4, 11, 1, 3), (4, 1, 1, 4, 11, 1, 3);
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 6);
            INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns,
                map_block_share_percent, map_height, map_width, vision_radius)
            VALUES ('mine', 'MINE', 2, 5, 77, 33, 12, 34, 8);
            """);
        var series = await ReadAsync("series");
        var presets = await ReadAsync("presets");
        var results = await QueryAsync(EarlierResults);
        Assert.AreEqual((6, 2, 4), (series.Length, presets.Length, results.Length));

        var run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual((0, 11), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        Assert.AreSequenceEqual(series, await ReadAsync("series"));
        Assert.AreSequenceEqual(presets, await ReadAsync("presets"));
        Assert.AreSequenceEqual(results.Order(), (await QueryAsync(EarlierResults)).Order());
        Assert.AreSequenceEqual(["preset 0 5 2 5 4", "result t -", "series 0 5 - 2 5 4"], await QueryAsync(EnemyValues));
        Assert.AreSequenceEqual(
            ["0 0 0"],
            await QueryAsync(
                """
                SELECT concat_ws(' ',
                    (SELECT count(*) FROM simulation.series WHERE model_id IS NOT NULL OR deleted_model_name IS NOT NULL),
                    (SELECT count(*) FROM simulation.presets WHERE model_id IS NOT NULL),
                    (SELECT count(*) FROM simulation.trainings))
                """));

        await using (var scenario = SeriesScenario.StartWithoutWaiting(database, TestContext.CancellationToken))
        {
            scenario.Brain.Know(13, 3);
            scenario.Brain.Know(14, 2);
            scenario.Brain.Know(15, 2);
            await scenario.Host.WaitUntilReadyAsync(TestContext.CancellationToken);
            Assert.AreEqual((1, 4L), await GetPlaceAsync(6));
            Assert.AreEqual((2, 4L), await GetPlaceAsync(5));

            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/4/resume"));
            foreach (var id in new[] { 4, 6, 5 })
            {
                await scenario.WaitForStateAsync(id, "Completed");
            }

            Assert.AreSequenceEqual(
                ["6 5"],
                await QueryAsync("SELECT string_agg(id::text, ' ' ORDER BY first_started) FROM simulation.series WHERE id > 4"));

            async Task<(int Before, long? HeldBy)> GetPlaceAsync(long id)
            {
                var queue = (await scenario.GetAsync(id)).Queue!;
                return (queue.Before, queue.HeldBy?.Id);
            }
        }

        series = await ReadAsync("series");
        run = await MigrationRunner.RunAsync(database, TestContext.CancellationToken);

        Assert.AreEqual((0, 0), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        Assert.AreSequenceEqual(series, await ReadAsync("series"));
        Assert.AreSequenceEqual(presets, await ReadAsync("presets"));

        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, TestContext.CancellationToken);

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, TestContext.CancellationToken);

        // Without the columns that are new.
        Task<string[]> ReadAsync(string table) => QueryAsync(
            $"SELECT (to_jsonb(item) - '{{model_id,deleted_model_name,{EnemyColumns},{SavedRows.ProbabilitiesOfSeries}}}'::text[])::text FROM simulation.{table} item ORDER BY item.id");
    }

    /// <summary>
    /// They were played without diagonal moves (spec 0011, requirement 9). Series 1 is completed, 2 stopped, 3 interrupted
    /// and 4 waits in the queue.
    /// </summary>
    [TestMethod]
    [DataRow("0007", 15)]
    [DataRow("0008", 14)]
    [DataRow("0005", 13, DisplayName = "0005, the last one before the diagonal moves")]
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
