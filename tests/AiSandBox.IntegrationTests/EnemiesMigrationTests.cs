using System.Net;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0014, AC-19: a database of the version directly before the enemies (feature 0015), filled with everything that it
/// could have, migrated by the real runner and used by the real Host.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EnemiesMigrationTests
{
    private const string NewSeriesColumns =
        "enemy_way,enemy_value,map_enemy_count,map_enemy_distance,ready_map_enemy_count,enemy_speed,enemy_vision_radius,enemy_brain,"
        + "enemy_model_id,deleted_enemy_model_name," + SavedRows.ProbabilitiesOfSeries;

    private const string NewTrainingColumns =
        "enemy_way,enemy_value,learns,learnings_per_phase,actor_brain,model_id,enemy_count,enemy_distance,enemy_speed,enemy_vision_radius,enemy_brain,enemy_model_id,"
        + "caught_penalty,enemy_catch_reward,enemy_catch_bonus,enemy_exit_penalty,enemy_penalty,hero_learnings,enemy_learnings,"
        + "hero_model_stage,enemy_model_stage,deleted_opponent_name," + SavedRows.WallPenaltiesOfTrainings;

    private static readonly EnemiesDto NoEnemies =
        new() { Way = "FixedNumber", Value = null, Count = 0, Distance = 5, Speed = 2, VisionRadius = 5, Brain = "Chaser" };

    /// <summary>The rows without the new columns, and with xmin where the migration must not write at all.</summary>
    private static readonly string[] OldRows =
    [
        $"SELECT (to_jsonb(item) - '{{{NewSeriesColumns}}}'::text[])::text FROM simulation.series item ORDER BY id",
        $"SELECT (to_jsonb(item) - '{{{NewSeriesColumns}}}'::text[])::text FROM simulation.presets item ORDER BY id",
        $"SELECT (to_jsonb(item) - '{{all_steps,caught_by,{SavedRows.CollisionsOfResults}}}'::text[])::text FROM simulation.episode_results item ORDER BY series_id, number",
        "SELECT concat_ws(' ', to_jsonb(item), xmin) FROM simulation.recordings item ORDER BY series_id, number",
        "SELECT concat_ws(' ', to_jsonb(item), xmin) FROM simulation.ready_maps item ORDER BY series_id",
        $"SELECT (to_jsonb(item) - '{{{NewTrainingColumns}}}'::text[])::text FROM simulation.trainings item ORDER BY id",
        $"SELECT (to_jsonb(item) - '{{with_enemies,latest_caught,{SavedRows.LaterColumnsOfStages}}}'::text[])::text FROM simulation.training_stages item ORDER BY training_id, number",
        "SELECT (to_jsonb(item) - '{side}'::text[])::text FROM simulation.trained_models item ORDER BY training_id",
    ];

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// Series 1 is completed on generated maps, with recordings of the versions 1 and 2. 2 is stopped on a ready map, 3 is
    /// completed on the map of a step of series 1, 4 is stopped and plays with a saved model, 5 waits in the queue.
    /// </summary>
    [TestMethod]
    public async Task EverythingOfTheVersionBeforeStaysAndHasNoEnemies()
    {
        var database = await server.CreateDatabaseAsync(Token);
        await ExecuteAsync(SavedRows.ReadFixture("schema-0015.sql"));
        await ExecuteAsync(GetRows());
        var before = await ReadOldRowsAsync();
        Assert.AreSequenceEqual([5, 3, 5, 2, 2, 1, 2, 1], before.Select(rows => rows.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 10), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        var after = await ReadOldRowsAsync();
        foreach (var (rows, expected, actual) in OldRows.Zip(before, after))
        {
            Assert.AreSequenceEqual(expected, actual, rows);
        }

        // Number and distance only with a generated map, the number of a ready map only with one.
        Assert.AreSequenceEqual(
            ["1: 0 5 - 2 5 4", "2: - - 0 2 5 4", "3: - - 0 2 5 4", "4: 0 5 - 2 5 4", "5: 0 5 - 2 5 4"],
            await QueryAsync(
                """
                SELECT id || ': ' || concat_ws(' ', coalesce(map_enemy_count::text, '-'), coalesce(map_enemy_distance::text, '-'),
                    coalesce(ready_map_enemy_count::text, '-'), enemy_speed, enemy_vision_radius, enemy_brain)
                FROM simulation.series ORDER BY id
                """));
        Assert.AreSequenceEqual(
            ["0 5 2 5 4"],
            await QueryAsync(
                """
                SELECT DISTINCT concat_ws(' ', map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain)
                FROM simulation.presets
                """));
        Assert.AreSequenceEqual(
            ["3 3 -", "4 4 -", "5 5 -", "10 10 -", "11 11 -"],
            await QueryAsync(
                """
                SELECT concat_ws(' ', steps, all_steps, coalesce(caught_by::text, '-')) FROM simulation.episode_results
                ORDER BY steps
                """));

        // The hero has learned, without enemies, and its model is that of the last finished stage.
        Assert.AreSequenceEqual(
            ["1 0 5 2 5 2 1 false 0"],
            await QueryAsync(
                """
                SELECT DISTINCT concat_ws(' ', learns, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius,
                    hero_model_stage, model.side, with_enemies::text, latest_caught)
                FROM simulation.trainings training
                JOIN simulation.training_stages stage ON stage.training_id = training.id
                JOIN simulation.trained_models model ON model.training_id = training.id
                WHERE num_nulls(learnings_per_phase, actor_brain, model_id, enemy_brain, enemy_model_id, caught_penalty, enemy_catch_reward,
                    enemy_catch_bonus, enemy_exit_penalty, enemy_penalty, hero_learnings, enemy_learnings, enemy_model_stage,
                    deleted_opponent_name) = 14
                """));
        Assert.AreSequenceEqual(
            [],
            await QueryAsync(
                """
                SELECT table_name || '.' || column_name FROM information_schema.columns
                WHERE table_schema = 'simulation' AND column_default IS NOT NULL
                """));

        await UseAsync(database);
        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, Token);

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, Token);

        async Task<string[][]> ReadOldRowsAsync()
        {
            var tables = new List<string[]>();
            foreach (var rows in OldRows)
            {
                tables.Add(await QueryAsync(rows));
            }

            return [.. tables];
        }
    }

    private async Task UseAsync(string database)
    {
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, Token);
        foreach (var (seed, episodes) in new[] { (12L, 3), (14L, 3), (15L, 2) })
        {
            scenario.Brain.Know(seed, episodes);
        }

        await scenario.Host.WaitUntilReadyAsync(Token);
        foreach (var id in new[] { 2, 4 })
        {
            Assert.AreEqual(("Stopped", 1), ((await scenario.GetAsync(id)).State, (await scenario.GetAsync(id)).Done));
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        }

        for (var id = 1; id <= 5; id++)
        {
            var series = await scenario.WaitForStateAsync(id, "Completed");
            Assert.AreEqual((series.Episodes, 0), (series.Done, series.Failed), $"Series {id}");
            Assert.AreEqual(
                id is 2 or 3 ? NoEnemies with { Way = null, Distance = null } : NoEnemies, series.Enemies, $"Series {id}");
        }

        // The episodes that were played now are of the same kind as the old ones.
        Assert.AreSequenceEqual(
            ["0"],
            await scenario.QueryAsync(
                "SELECT count(*)::text FROM simulation.episode_results WHERE all_steps <> steps OR caught_by IS NOT NULL"));

        var recordings = (await scenario.ReadAsync<RecordingListDto>("/series/1/recordings")).Items;
        Assert.AreSequenceEqual(
            [(1, "ExitReached", null, 10, 10), (2, "ExitReached", null, 11, 11)],
            recordings.OrderBy(item => item.Episode)
                .Select(item => (item.Episode, item.Outcome, item.CaughtBy, item.Steps, item.AllSteps)));
        foreach (var recording in recordings)
        {
            var path = $"/series/1/recordings/{recording.Episode}";
            var steps = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps");
            Assert.AreSequenceEqual(Enumerable.Range(1, recording.AllSteps), steps.Items.Select(step => step.Number));
            Assert.IsTrue(steps.Items.All(step => step.EnemyView is null && step.Visible is not null));
            var state = await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step={recording.AllSteps}");
            Assert.IsNull(state.EnemyView);
            var (actor, exit) = (state.Objects.Single(item => item.Kind == "actor"), state.Objects.Single(item => item.Kind == "exit"));
            Assert.AreEqual((exit.X, exit.Y), (actor.X, actor.Y));
        }

        var presets = await scenario.ReadAsync<PresetDto[]>("/presets");
        Assert.AreSequenceEqual(
            [("Default", null), ("mine", null), ("model", 1L)],
            presets.Select(preset => (preset.Name, preset.ModelId)).OrderBy(preset => preset.Name, StringComparer.Ordinal));
        Assert.IsTrue(presets.All(preset => preset.Enemies == NoEnemies));
    }

    private static string GetRows() =>
        $$"""
        INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
            latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes, max_turns,
            map_block_share_percent, map_height, map_width, vision_radius, recording_maximum, recording_outcome,
            ready_map_width, ready_map_height, ready_map_series_id, ready_map_episode, ready_map_step, model_id)
        VALUES
            (1, -7, 1, 5, 1, 2, 0, 0, '1 s', 2, '1 s', now(), now(), now(), 1, 3, 2, 50, 10, 3, 4, 4, 100, 1,
                NULL, NULL, NULL, NULL, NULL, NULL),
            (2, 12, 1, 3, 2, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 2, 3, 3, 50, NULL, NULL, NULL, 3, NULL, NULL,
                4, 3, NULL, NULL, NULL, NULL),
            (3, 13, 1, 5, 3, 0, 1, 0, '1 s', 1, '1 s', now(), now(), now(), 1, 3, 1, 1, NULL, NULL, NULL, 5, NULL, NULL,
                4, 3, 1, 1, 3, NULL),
            (4, 14, 1, 3, 4, 1, 0, 0, '1 s', 1, '1 s', now(), now(), NULL, 3, 3, 3, 50, 10, 3, 4, 3, NULL, NULL,
                NULL, NULL, NULL, NULL, NULL, 1),
            (5, 15, NULL, 1, 5, 0, 0, 0, '0', 0, '0', now(), NULL, NULL, 1, 3, 2, 50, 10, 3, 4, 5, NULL, NULL,
                NULL, NULL, NULL, NULL, NULL, NULL);
        SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 5);
        INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, blocked_steps, shortest_path)
        VALUES (1, 1, 1, 4, 10, 3, 2), (1, 2, 1, 4, 11, 1, 5), (2, 1, 1, 2, 5, 0, 3), (3, 1, 2, 1, 3, 0, 3),
            (4, 1, 1, 2, 4, 0, 3);
        INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
        VALUES (1, 1, 2, now(), '{{SavedRows.ReadFixture("recording-v2.json")}}'),
            (1, 2, 1, now(), '{{SavedRows.ReadFixture("recording-v1.json")}}');
        INSERT INTO simulation.ready_maps (series_id, format_version, body)
        VALUES (2, 1, '{{SavedRows.ReadFixture("ready-map-v1.json")}}'), (3, 1, '{{SavedRows.ReadFixture("ready-map-v1.json")}}');
        INSERT INTO simulation.trainings (id, revision, name, normalized_name, seed, state, queue_position, trainer, created,
            started, ended, threshold_not_reached, actor_speed, block_share_percent, exit_reward, penalty, threshold_percent,
            vision_radius)
        VALUES (1, 8, 'Old', 'OLD', 6, 3, 2, '{"Versions": {"torch": "2.16.0"}, "LearningParameters": {"gamma": "0.99"} }',
            now(), now(), now(), false, 3, 20, 1, -1, 80, 3);
        INSERT INTO simulation.training_stages (training_id, number, games, steps_per_game, state, episodes, latest_episodes,
            latest_won, latest_won_steps, running_time, wanted_episodes, max_turns, width, height)
        VALUES (1, 1, 8, 2048, 3, 150, 150, 140, 900, '61 s', 150, 200, 10, 10),
            (1, 2, 4, 3600, 3, 110, 110, 100, 900, '61 s', 110, 400, 50, 20);
        INSERT INTO simulation.trained_models (training_id, stage, input_version, onnx)
        VALUES (1, 2, 1, decode('{{Convert.ToHexString(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-r3.onnx")))}}', 'hex'));
        SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 1);
        INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns, map_block_share_percent,
            map_height, map_width, vision_radius, model_id)
        VALUES ('mine', 'MINE', 2, 5, 77, 33, 12, 34, 8, NULL), ('model', 'MODEL', 3, 1, 7, 0, 100, 150, 3, 1);
        """;
}
