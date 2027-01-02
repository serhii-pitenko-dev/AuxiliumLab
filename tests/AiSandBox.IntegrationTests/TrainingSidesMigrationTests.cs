using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using Aisandbox.Training.V1;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0014, AC-19, for the trainings: a database with enemies but without the sides of a training, filled with trainings in
/// every state and with everything that uses their models, migrated by the real runner and used by the real Host.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingSidesMigrationTests
{
    private const int Radius = 3;

    private const string NewTrainingColumns =
        "enemy_way,enemy_value,learns,learnings_per_phase,actor_brain,model_id,enemy_count,enemy_distance,enemy_speed,enemy_vision_radius,enemy_brain,enemy_model_id,"
        + "caught_penalty,enemy_catch_reward,enemy_catch_bonus,enemy_exit_penalty,enemy_penalty,hero_learnings,enemy_learnings,"
        + "hero_model_stage,enemy_model_stage,deleted_opponent_name," + SavedRows.WallPenaltiesOfTrainings;

    private const string TrainerJson =
        """{"Versions": {"torch": "2.16.0"}, "LearningParameters": {"gamma": "0.99"}}""";

    /// <summary>With xmin where the migration must not write at all.</summary>
    private static readonly string[] OldRows =
    [
        $"SELECT (to_jsonb(item) - '{{{NewTrainingColumns}}}'::text[])::text FROM simulation.trainings item ORDER BY id",
        $"SELECT (to_jsonb(item) - '{{with_enemies,latest_caught,{SavedRows.LaterColumnsOfStages}}}'::text[])::text FROM simulation.training_stages item ORDER BY training_id, number",
        "SELECT (to_jsonb(item) - '{side}'::text[])::text FROM simulation.trained_models item ORDER BY training_id",
        $"SELECT (to_jsonb(item) - '{{enemy_way,enemy_value,enemy_model_id,deleted_enemy_model_name,{SavedRows.ProbabilitiesOfSeries}}}'::text[])::text FROM simulation.series item ORDER BY id",
        "SELECT (to_jsonb(item) - '{enemy_way,enemy_value,enemy_model_id}'::text[])::text FROM simulation.presets item ORDER BY id",
        $"SELECT concat_ws(' ', to_jsonb(item) - '{{{SavedRows.CollisionsOfResults}}}'::text[], xmin) FROM simulation.episode_results item ORDER BY series_id, number",
    ];

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task TrainingsOfEveryStateAndWhatUsesTheirModelsStay()
    {
        var database = await server.CreateDatabaseAsync(Token);
        await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture("schema-0014-enemies.sql"), Token);
        await PostgresServer.ExecuteAsync(database, GetRows(), Token);
        var before = await ReadOldRowsAsync();
        Assert.AreSequenceEqual([7, 14, 4, 5, 3, 4], before.Select(rows => rows.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 9), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        foreach (var (rows, expected, actual) in OldRows.Zip(before, await ReadOldRowsAsync()))
        {
            Assert.AreSequenceEqual(expected, actual, rows);
        }

        // The model of a training is that of its last finished stage, whatever became of the training.
        Assert.AreSequenceEqual(
            ["1: -", "2: -", "3: 1", "4: 2", "5: 2", "6: -", "7: 1"],
            await QueryAsync(
                """
                SELECT id || ': ' || coalesce(hero_model_stage::text, '-') FROM simulation.trainings
                WHERE (learns, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius) = (1, 0, 5, 2, 5)
                    AND num_nulls(learnings_per_phase, actor_brain, model_id, enemy_brain, enemy_model_id, caught_penalty, enemy_catch_reward,
                        enemy_catch_bonus, enemy_exit_penalty, enemy_penalty, hero_learnings, enemy_learnings,
                        enemy_model_stage, deleted_opponent_name) = 14
                ORDER BY id
                """));
        Assert.AreSequenceEqual(
            ["3 1 1", "4 2 1", "5 2 1", "7 1 1"],
            await QueryAsync("SELECT concat_ws(' ', training_id, stage, side) FROM simulation.trained_models ORDER BY training_id"));
        Assert.AreSequenceEqual(
            ["14"],
            await QueryAsync(
                "SELECT count(*)::text FROM simulation.training_stages WHERE NOT with_enemies AND latest_caught = 0"));
        Assert.AreSequenceEqual(
            ["0"],
            await QueryAsync(
                """
                SELECT ((SELECT count(*) FROM simulation.series
                    WHERE enemy_model_id IS NOT NULL OR deleted_enemy_model_name IS NOT NULL)
                    + (SELECT count(*) FROM simulation.presets WHERE enemy_model_id IS NOT NULL))::text
                """));

        // Neither a value of the database that hides a forgotten one, nor a value that can be missing.
        Assert.AreSequenceEqual(
            [],
            await QueryAsync(
                """
                SELECT table_name || '.' || column_name FROM information_schema.columns
                WHERE table_schema = 'simulation' AND (column_default IS NOT NULL OR (is_nullable = 'YES'
                    AND (table_name, column_name) IN (('trainings', 'learns'), ('trainings', 'enemy_way'), ('trainings', 'enemy_value'),
                        ('trainings', 'enemy_distance'), ('trainings', 'enemy_speed'), ('trainings', 'enemy_vision_radius'),
                        ('training_stages', 'with_enemies'), ('training_stages', 'latest_caught'), ('trained_models', 'side'))))
                """));

        await UseAsync(database);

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

    /// <summary>Everything is read over the API. What waited is played, what was running has failed as after any restart.</summary>
    private async Task UseAsync(string database)
    {
        var isEnemyAsked = false;
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, game) => 1 + game, message =>
        {
            isEnemyAsked |= message.StartTraining?.InputVersion is > 1
                || message.Step?.Deciders.Any(actor => actor.Side != Side.Hero) is true;
            return Task.FromResult(false);
        }));
        await using var scenario = SeriesScenario.StartWithoutWaiting(
            database, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(23, 3);
        scenario.Brain.Know(24, 2);
        await scenario.Host.WaitUntilReadyAsync(Token);
        TrainingDto waiting = null!;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                waiting = await scenario.ReadAsync<TrainingDto>("/trainings/1");
                return (waiting.Ended is not null, $"Last seen: {waiting}");
            },
            Token);

        Assert.AreEqual(("Completed", true, 1.25m, -2.5m), (waiting.State, waiting.HasUsableModel, waiting.ExitReward, waiting.Penalty));
        Assert.IsFalse(isEnemyAsked, "It goes on as a training without enemies.");
        Assert.AreEqual(new TrainingSideDto("Hero", waiting.Stages.Count, true, false), waiting.Sides.Single());

        var states = new List<(long, string, bool, bool, string?)>();
        foreach (var id in Enumerable.Range(2, 6))
        {
            var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
            states.Add((id, training.State, training.HasUsableModel, training.ThresholdNotReached, training.Failure?.Code));
            Assert.AreEqual(("Hero", null, null, null), (training.Learns, training.Brain, training.ModelId, training.CaughtPenalty));
            Assert.AreEqual(
                new EnemiesDto { Way = "FixedNumber", Value = null, Count = 0, Distance = 5, Speed = 2, VisionRadius = 5, Brain = null },
                training.Enemies);
            Assert.IsNull(training.EnemyRewards);

            // How often it has learned was not counted.
            Assert.AreEqual(new TrainingSideDto("Hero", null, training.HasUsableModel, false), training.Sides.Single());
            Assert.IsTrue(training.Stages.All(stage => stage is { WithEnemies: false, StepsPerGame: 2048, ThresholdPercent: 80 }));
            Assert.IsTrue(training.Stages.Where(stage => stage.Episodes > 0).All(stage => stage.CaughtRate == 0));
        }

        Assert.AreSequenceEqual(
            [
                (2, "Failed", false, false, "Interrupted"), (3, "Failed", true, false, "Interrupted"),
                (4, "Completed", true, false, null), (5, "Completed", true, true, null),
                (6, "Failed", false, false, "TrainerNotAvailable"), (7, "Failed", true, false, "TrainerFailed"),
            ],
            states);
        Assert.AreEqual(7, (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Total);
        Assert.AreSequenceEqual(
            [
                new ModelDto(7, "T7", "Hero", Radius, SeesEnemies: false, TrainingFailed: true),
                new ModelDto(5, "T5", "Hero", Radius, SeesEnemies: false, TrainingFailed: false),
                new ModelDto(4, "T4", "Hero", Radius, SeesEnemies: false, TrainingFailed: false),
                new ModelDto(3, "T3", "Hero", Radius, SeesEnemies: false, TrainingFailed: true),
                new ModelDto(1, "T1", "Hero", Radius, SeesEnemies: false, TrainingFailed: false),
            ],
            await scenario.ReadAsync<ModelDto[]>("/models"));

        // Series: 1 completed, 2 with a model that is deleted, 3 stopped, 4 waits, 5 with enemies and without a model.
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/3/resume"));
        foreach (var (id, model, name, isDeleted, enemies) in new (long, long?, string?, bool, int)[]
        {
            (1, 4, "T4", false, 0), (2, 99, "Gone", true, 0), (3, 4, "T4", false, 2), (4, 7, "T7", false, 0), (5, null, null, false, 3),
        })
        {
            var series = await scenario.WaitForStateAsync(id, "Completed");
            Assert.AreEqual((model, name, isDeleted, 0), (series.ModelId, series.ModelName, series.ModelDeleted, series.Failed), $"Series {id}");
            Assert.AreEqual(
                (enemies, "Chaser", null, null, false),
                (series.Enemies.Count, series.Enemies.Brain, series.Enemies.ModelId, series.Enemies.ModelName, series.Enemies.ModelDeleted));
        }

        var presets = await scenario.ReadAsync<PresetDto[]>("/presets");
        Assert.AreSequenceEqual(
            [("Default", null, 0, null), ("against", 5L, 2, "T5"), ("model", 4L, 0, "T4")],
            presets.OrderBy(preset => preset.Name, StringComparer.Ordinal)
                .Select(preset => (preset.Name, preset.ModelId, preset.Enemies.Count, preset.ModelName)));

        // The checks of use and the names that stay work with the old rows.
        using (var refused = await scenario.Host.Client.DeleteAsync("/api/trainings/4", Token))
        {
            var problem = JsonElement.Parse(await refused.Content.ReadAsStringAsync(Token));
            Assert.AreEqual(
                (HttpStatusCode.Conflict, "ModelInUse", """["model"]""", "[]", "[]"),
                (refused.StatusCode, problem.GetProperty("code").GetString(), problem.GetProperty("presetNames").GetRawText(),
                    problem.GetProperty("seriesIds").GetRawText(), problem.GetProperty("trainingNames").GetRawText()));
        }

        using (var deleted = await scenario.Host.Client.DeleteAsync("/api/trainings/7", Token))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        }

        Assert.AreEqual(("T7", true), ((await scenario.GetAsync(4)).ModelName, (await scenario.GetAsync(4)).ModelDeleted));
    }

    /// <summary>
    /// Trainings: 1 waits, 2 was running in its first stage, 3 in its second one, 4 is completed, 5 is completed below its
    /// threshold, 6 has failed before its first stage, 7 in its second one.
    /// </summary>
    private static string GetRows()
    {
        var onnx = $"decode('{Convert.ToHexString(Model)}', 'hex')";
        return $$"""
            INSERT INTO simulation.trainings (id, revision, request_key, name, normalized_name, seed, state, queue_position,
                trainer, created, started, ended, threshold_not_reached, failure_reason, failure_stage, failure_episodes,
                failure_time, actor_speed, block_share_percent, exit_reward, penalty, threshold_percent, vision_radius)
            VALUES
                (1, 1, 'key', 'T1', 'T1', 5, 1, 20, NULL, now(), NULL, NULL, false, NULL, NULL, NULL, NULL, 3, 0, 1.25, -2.5, 80, 3),
                (2, 3, NULL, 'T2', 'T2', 5, 2, 2, '{{TrainerJson}}', now(), now(), NULL, false, NULL, NULL, NULL, NULL, 3, 20, 1, -1, 80, 3),
                (3, 5, NULL, 'T3', 'T3', 5, 2, 3, '{{TrainerJson}}', now(), now(), NULL, false, NULL, NULL, NULL, NULL, 3, 20, 1, -1, 80, 3),
                (4, 7, NULL, 'T4', 'T4', 5, 3, 4, '{{TrainerJson}}', now(), now(), now(), false, NULL, NULL, NULL, NULL, 3, 20, 1, -1, 80, 3),
                (5, 7, NULL, 'T5', 'T5', 5, 3, 5, '{{TrainerJson}}', now(), now(), now(), true, NULL, NULL, NULL, NULL, 3, 20, 1, -1, 80, 3),
                (6, 2, NULL, 'T6', 'T6', 5, 4, 6, NULL, now(), now(), now(), false, 1, NULL, NULL, now(), 3, 20, 1, -1, 80, 3),
                (7, 6, NULL, 'T7', 'T7', 5, 4, 7, '{{TrainerJson}}', now(), now(), now(), false, 2, 2, 7, now(), 3, 20, 1, -1, 80, 3);
            SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 7);
            INSERT INTO simulation.training_stages (training_id, number, games, steps_per_game, state, episodes, latest_episodes,
                latest_won, latest_won_steps, running_time, wanted_episodes, max_turns, width, height)
            SELECT id, number, 8, 2048, state, CASE WHEN state = 1 THEN 0 ELSE 100 END, CASE WHEN state = 1 THEN 0 ELSE 100 END,
                CASE state WHEN 3 THEN 90 WHEN 4 THEN 9 ELSE 0 END, CASE state WHEN 3 THEN 900 WHEN 4 THEN 90 ELSE 0 END,
                '1 s', 100, 40, 10, 10
            FROM (VALUES (1, 1, 1), (1, 2, 1), (2, 1, 2), (2, 2, 1), (3, 1, 4), (3, 2, 2), (4, 1, 4), (4, 2, 3), (5, 1, 4),
                (5, 2, 4), (6, 1, 1), (6, 2, 1), (7, 1, 3), (7, 2, 2)) AS stage (id, number, state);
            INSERT INTO simulation.trained_models (training_id, stage, input_version, onnx)
            VALUES (3, 1, 1, {{onnx}}), (4, 2, 1, {{onnx}}), (5, 2, 1, {{onnx}}), (7, 1, 1, {{onnx}});
            INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
                latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes, max_turns,
                map_block_share_percent, map_height, map_width, vision_radius, model_id, deleted_model_name,
                map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain)
            VALUES
                (1, 21, 1, 5, 8, 1, 0, 0, '1 s', 1, '1 s', now(), now(), now(), 3, 3, 1, 50, 10, 10, 10, 3, 4, NULL, 0, 5, 2, 5, 4),
                (2, 22, 1, 5, 9, 1, 0, 0, '1 s', 1, '1 s', now(), now(), now(), 3, 3, 1, 50, 10, 10, 10, 3, 99, 'Gone', 0, 5, 2, 5, 4),
                (3, 23, 1, 3, 10, 0, 1, 0, '1 s', 1, '1 s', now(), now(), NULL, 3, 3, 3, 50, 10, 10, 10, 3, 4, NULL, 2, 3, 1, 4, 4),
                (4, 24, NULL, 1, 21, 0, 0, 0, '0', 0, '0', now(), NULL, NULL, 3, 3, 2, 50, 10, 10, 10, 3, 7, NULL, 0, 5, 2, 5, 4),
                (5, 25, 1, 5, 12, 0, 1, 0, '1 s', 1, '1 s', now(), now(), now(), 1, 3, 1, 50, 10, 10, 10, 5, NULL, NULL, 3, 5, 2, 5, 4);
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 5);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path,
                caught_by)
            VALUES (1, 1, 1, 4, 10, 10, 3, 2, NULL), (2, 1, 1, 4, 10, 10, 3, 2, NULL), (3, 1, 3, 2, 5, 7, 0, 3, 13),
                (5, 1, 3, 2, 5, 9, 0, 3, 13);
            INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns, map_block_share_percent,
                map_height, map_width, vision_radius, model_id, map_enemy_count, map_enemy_distance, enemy_speed,
                enemy_vision_radius, enemy_brain)
            VALUES ('model', 'MODEL', 3, 1, 7, 0, 100, 150, 3, 4, 0, 5, 2, 5, 4),
                ('against', 'AGAINST', 3, 1, 7, 0, 100, 150, 3, 5, 2, 6, 3, 4, 1);
            """;
    }
}
