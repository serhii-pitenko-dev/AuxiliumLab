using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using Aisandbox.Training.V1;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0014, AC-19, for the third migration of the feature: a database in which only one side of a training learns, with
/// trainings of the hero and of the enemies in every state and with what uses their models. Migrated by the real runner and used
/// by the real Host, which then also trains both sides.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingPhasesMigrationTests
{
    private const int Radius = 3;

    /// <summary>With xmin where no migration must write. Trainings, series and presets get the way of the enemies (feature 0021).</summary>
    private static readonly string[] OldRows =
    [
        $"SELECT (to_jsonb(item) - '{{learnings_per_phase,enemy_way,enemy_value,{SavedRows.WallPenaltiesOfTrainings}}}'::text[])::text FROM simulation.trainings item ORDER BY id",
        $"SELECT concat_ws(' ', to_jsonb(item) - '{{{SavedRows.LaterColumnsOfStages}}}'::text[], xmin) FROM simulation.training_stages item ORDER BY training_id, number",
        "SELECT concat_ws(' ', to_jsonb(item), xmin) FROM simulation.trained_models item ORDER BY training_id",
        $"SELECT (to_jsonb(item) - '{{enemy_way,enemy_value,{SavedRows.ProbabilitiesOfSeries}}}'::text[])::text FROM simulation.series item ORDER BY id",
        "SELECT (to_jsonb(item) - '{enemy_way,enemy_value}'::text[])::text FROM simulation.presets item ORDER BY id",
        $"SELECT concat_ws(' ', to_jsonb(item) - '{{{SavedRows.CollisionsOfResults}}}'::text[], xmin) FROM simulation.episode_results item ORDER BY series_id, number",
    ];

    private static readonly byte[] Model = ReadModel("model-v2-r3.onnx");

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task TrainingsOfOneSideStayAndGoOnAndBothSidesCanLearn()
    {
        var database = await server.CreateDatabaseAsync(Token);
        await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture("schema-0014-enemies.sql"), Token);
        await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture("schema-0014-sides.sql"), Token);
        await PostgresServer.ExecuteAsync(database, GetRows(), Token);
        var before = await ReadOldRowsAsync();
        Assert.AreSequenceEqual([6, 12, 4, 2, 2, 2], before.Select(rows => rows.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 7), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        foreach (var (rows, expected, actual) in OldRows.Zip(before, await ReadOldRowsAsync()))
        {
            Assert.AreSequenceEqual(expected, actual, rows);
        }

        Assert.AreSequenceEqual(
            ["0"],
            await PostgresServer.QueryAsync(
                database, "SELECT count(learnings_per_phase)::text FROM simulation.trainings", Token));
        Assert.AreSequenceEqual(
            ["YES -"],
            await PostgresServer.QueryAsync(
                database,
                """
                SELECT concat_ws(' ', is_nullable, coalesce(column_default, '-')) FROM information_schema.columns
                WHERE (table_schema, table_name, column_name) = ('simulation', 'trainings', 'learnings_per_phase')
                """,
                Token));
        await UseAsync(database);

        async Task<string[][]> ReadOldRowsAsync()
        {
            var tables = new List<string[]>();
            foreach (var rows in OldRows)
            {
                tables.Add(await PostgresServer.QueryAsync(database, rows, Token));
            }

            return [.. tables];
        }
    }

    private async Task UseAsync(string database)
    {
        var starts = new List<StartTraining>();
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, game) => 1 + game, message =>
        {
            if (message.StartTraining is { } start)
            {
                starts.Add(start);
            }

            return Task.FromResult(false);
        }));
        await using var scenario = SeriesScenario.StartWithoutWaiting(
            database, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 1000);
        scenario.Brain.Know(22, 3);
        await scenario.Host.WaitUntilReadyAsync(Token);

        // What waited is played as it was set. Threshold: 100 percent, so nothing depends on how it is played.
        var hero = await WaitForEndAsync(scenario, 1);
        var enemies = await WaitForEndAsync(scenario, 2);
        Assert.AreEqual(
            ("Completed", "Hero", null, "TrainedModel", 4L, "T4", -2.5m),
            (hero.State, hero.Learns, hero.LearningsPerPhase, hero.Enemies.Brain, hero.Enemies.ModelId, hero.Enemies.ModelName,
                hero.CaughtPenalty));
        Assert.AreSequenceEqual(
            [("NotReached", 80, false), ("NotReached", 100, true)],
            hero.Stages.Select(stage => (stage.State, stage.ThresholdPercent!.Value, stage.WithEnemies)));
        Assert.AreEqual(
            ("Completed", "Enemies", null, "GoRight"),
            (enemies.State, enemies.Learns, enemies.LearningsPerPhase, enemies.Brain));
        Assert.AreEqual(new TrainingSideDto("Enemy", 2, HasUsableModel: true, SeesEnemies: true), enemies.Sides.Single());
        Assert.AreSequenceEqual(
            [(0, Side.Hero), (0, Side.Enemy)], starts.Select(start => (start.LearningsPerPhase, start.Sides.Single().Side)));

        var states = new List<(string, string, string?, bool, bool, string, int?, int?)>();
        foreach (var id in Enumerable.Range(3, 4))
        {
            var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
            var side = training.Sides.Single();
            states.Add((training.Learns, training.State, training.Failure?.Code, training.ThresholdNotReached, side.HasUsableModel,
                string.Join(' ', training.Stages.Select(stage => stage.State)), side.Learnings, training.ThresholdPercent));
            Assert.IsNull(training.LearningsPerPhase);
            Assert.AreEqual(id != 6, side.SeesEnemies);
        }

        Assert.AreSequenceEqual(
            [
                ("Hero", "Failed", "Interrupted", false, true, "Reached Running", 3, 30),
                ("Enemies", "Completed", null, false, true, "NotReached Reached", 7, 30),
                ("Enemies", "Completed", null, true, true, "NotReached NotReached", 4, 30),
                ("Hero", "Failed", "TrainerFailed", false, true, "Reached Running", null, 80),
            ],
            states);

        // A stopped series goes on with the model of the enemies, and the presets keep both models.
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/2/resume"));
        var series = await scenario.WaitForStateAsync(2, "Completed");
        Assert.AreEqual((3, 0, 4L, "T4"), (series.Won + series.Lost, series.Failed, series.Enemies.ModelId, series.Enemies.ModelName));
        var preset = (await scenario.ReadAsync<PresetDto[]>("/presets")).Single(item => item.Name == "both");
        Assert.AreEqual((3L, "T3", 4L, "T4"), (preset.ModelId, preset.ModelName, preset.Enemies.ModelId, preset.Enemies.ModelName));

        var (status, text, _) = await scenario.PostAsync("/trainings", new StartTrainingDto
        {
            Learns = "BothInTurns",
            LearningsPerPhase = 100,
            Seed = 5,
            VisionRadius = Radius,
            Enemies = new EnemySettingsDto { Count = 1, VisionRadius = Radius },
            Stages = [new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 2 }],
        });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var both = await WaitForEndAsync(scenario, JsonElement.Parse(text).GetProperty("id").GetInt64());
        Assert.AreEqual(
            ("Completed", "BothInTurns", 100, "Finished"), (both.State, both.Learns, both.LearningsPerPhase, both.Stages.Single().State));
        Assert.AreEqual(100, starts[^1].LearningsPerPhase);
        Assert.AreEqual(7, (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Total);
    }

    private static byte[] ReadModel(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private async Task<TrainingDto> WaitForEndAsync(SeriesScenario scenario, long id)
    {
        TrainingDto training = null!;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                return (training.Ended is not null, $"Last seen: {training}");
            },
            Token);
        return training;
    }

    /// <summary>
    /// Trainings: 1 of the hero waits, against the model of 4 and with a first stage without enemies; 2 of the enemies waits; 3 of
    /// the hero was running in its second stage; 4 of the enemies is completed; 5 of the enemies is completed below its threshold;
    /// 6 is from before the enemies, so its learnings are not known, and has failed.
    /// </summary>
    internal static string GetRows()
    {
        const string versions = """{"Versions": {"torch": "2.16.0"}, "LearningParameters": {"gamma": "0.99"}}""";
        var onnx = $"decode('{Convert.ToHexString(Model)}', 'hex')";
        var onnxOfVersion1 = $"decode('{Convert.ToHexString(ReadModel("model-r3.onnx"))}', 'hex')";
        return $$"""
            INSERT INTO simulation.trainings (id, revision, request_key, name, normalized_name, seed, state, queue_position,
                trainer, created, started, ended, threshold_not_reached, failure_reason, failure_stage, failure_episodes,
                failure_time, actor_speed, block_share_percent, exit_reward, penalty, threshold_percent, vision_radius,
                learns, actor_brain, model_id, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain,
                enemy_model_id, caught_penalty, enemy_catch_reward, enemy_catch_bonus, enemy_exit_penalty, enemy_penalty,
                hero_learnings, enemy_learnings, hero_model_stage, enemy_model_stage, deleted_opponent_name)
            VALUES
                (1, 1, 'key', 'T1', 'T1', 5, 1, 20, NULL, now(), NULL, NULL, false, NULL, NULL, NULL, NULL, 3, 0, 1.25, -0.5, 100, 3,
                    1, NULL, NULL, 2, 4, 1, 3, 3, 4, -2.5, NULL, NULL, NULL, NULL, 0, NULL, NULL, NULL, NULL),
                (2, 1, NULL, 'T2', 'T2', 5, 1, 21, NULL, now(), NULL, NULL, false, NULL, NULL, NULL, NULL, 3, 0, NULL, NULL, 100, 5,
                    2, 2, NULL, 2, 4, 1, 3, NULL, NULL, NULL, 1.5, 0.3, -2, -0.7, NULL, 0, NULL, NULL, NULL),
                (3, 5, NULL, 'T3', 'T3', 5, 2, 3, '{{versions}}', now(), now(), NULL, false, NULL, NULL, NULL, NULL, 3, 20, 1, -1, 30, 3,
                    1, NULL, NULL, 2, 5, 2, 5, 4, NULL, -1, NULL, NULL, NULL, NULL, 3, NULL, 1, NULL, NULL),
                (4, 7, NULL, 'T4', 'T4', 5, 3, 4, '{{versions}}', now(), now(), now(), false, NULL, NULL, NULL, NULL, 3, 20, NULL, NULL,
                    30, 5, 2, 2, NULL, 2, 5, 2, 3, NULL, NULL, NULL, 1, 0.2, -1, -1, NULL, 7, NULL, 2, NULL),
                (5, 7, NULL, 'T5', 'T5', 5, 3, 5, '{{versions}}', now(), now(), now(), true, NULL, NULL, NULL, NULL, 3, 20, NULL, NULL,
                    30, 5, 2, 3, 99, 2, 5, 2, 3, NULL, NULL, NULL, 1, 0.2, -1, -1, NULL, 4, NULL, 2, 'Gone'),
                (6, 6, NULL, 'T6', 'T6', 5, 4, 7, '{{versions}}', now(), now(), now(), false, 2, 2, 7, now(), 3, 20, 1, -1, 80, 3,
                    1, NULL, NULL, 0, 5, 2, 5, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, 1, NULL, NULL);
            SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 6);
            INSERT INTO simulation.training_stages (training_id, number, games, steps_per_game, state, episodes, latest_episodes,
                latest_won, latest_won_steps, running_time, wanted_episodes, max_turns, width, height, with_enemies, latest_caught)
            SELECT id, number, 8, CASE id WHEN 6 THEN 2048 END, state, CASE WHEN state = 1 THEN 0 ELSE 100 END,
                CASE WHEN state = 1 THEN 0 ELSE 100 END, CASE WHEN state = 1 THEN 0 ELSE won END,
                CASE WHEN state = 1 THEN 0 ELSE won * 9 END, '1 s', 100, 2, 10, 10, id <> 6 AND (id, number) <> (1, 1),
                CASE WHEN state = 1 THEN 0 ELSE caught END
            FROM (VALUES (1, 1, 1, 0, 0), (1, 2, 1, 0, 0), (2, 1, 1, 0, 0), (2, 2, 1, 0, 0), (3, 1, 3, 40, 50), (3, 2, 2, 1, 2),
                (4, 1, 4, 60, 20), (4, 2, 3, 50, 30), (5, 1, 4, 90, 5), (5, 2, 4, 80, 6), (6, 1, 3, 90, 0), (6, 2, 2, 3, 0))
                AS stage (id, number, state, won, caught);
            INSERT INTO simulation.trained_models (training_id, side, stage, input_version, onnx)
            VALUES (3, 1, 1, 2, {{onnx}}), (4, 2, 2, 2, {{onnx}}), (5, 2, 2, 2, {{onnx}}), (6, 1, 1, 1, {{onnxOfVersion1}});
            INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
                latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes, max_turns,
                map_block_share_percent, map_height, map_width, vision_radius, model_id, deleted_model_name,
                map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain, enemy_model_id,
                deleted_enemy_model_name)
            VALUES
                (1, 21, 1, 5, 8, 1, 0, 0, '1 s', 1, '1 s', now(), now(), now(), 3, 3, 1, 50, 10, 10, 10, 3, 3, NULL, 2, 5, 2, 3, 3, 98, 'Old'),
                (2, 22, 1, 3, 10, 0, 1, 0, '1 s', 1, '1 s', now(), now(), NULL, 2, 3, 3, 50, 10, 10, 10, 5, NULL, NULL, 2, 3, 1, 3, 3, 4, NULL);
            SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 2);
            INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path,
                caught_by)
            VALUES (1, 1, 1, 4, 10, 20, 3, 2, NULL), (2, 1, 3, 2, 5, 7, 0, 3, 13);
            INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns, map_block_share_percent,
                map_height, map_width, vision_radius, model_id, map_enemy_count, map_enemy_distance, enemy_speed,
                enemy_vision_radius, enemy_brain, enemy_model_id)
            VALUES ('both', 'BOTH', 3, 1, 7, 0, 100, 150, 3, 3, 2, 6, 3, 3, 3, 4);
            """;
    }
}
