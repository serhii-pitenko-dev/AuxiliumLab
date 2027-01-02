using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0022, AC-25: a database from directly before the feature, with everything of spec 0023, migrated by the real runner and used
/// by the real Host.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExperimentsMigrationTests
{
    private const string Key = "key-of-training";

    private static readonly string[] Tables = ["trainings", "training_stages", "training_points", "trained_models"];

    /// <summary>Of a training with enemies.</summary>
    private static readonly byte[] SavedModel = ReadModel("model-v2-r3.onnx");

    /// <summary>What the trainer sends for the waiting training, which has none.</summary>
    private static readonly byte[] NewModel = ReadModel("model-r3.onnx");

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task TrainingsOfBeforeAreUnchangedAndHaveNoExperiment()
    {
        var database = await server.CreateDatabaseAsync(Token);
        foreach (var fixture in new[]
        {
            "schema-0014-enemies.sql", "schema-0014-sides.sql", "schema-0014-phases.sql", "schema-0019.sql", "schema-0021.sql",
            "schema-0023.sql",
        })
        {
            await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture(fixture), Token);
        }

        await PostgresServer.ExecuteAsync(database, Rows, Token);
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(NewModel, (number, game) => 1 + ((number + game) % 9)));

        var before = await ReadAsync(database);
        Assert.AreSequenceEqual([3, 4, 2, 2], before.Select(rows => rows.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 1), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        var after = await ReadAsync(database);
        for (var table = 0; table < Tables.Length; table++)
        {
            Assert.AreSequenceEqual(before[table], after[table], Tables[table]);
        }

        await using var scenario = SeriesScenario.StartWithoutWaiting(database, Token, new() { ["Trainer:Address"] = trainer.Address });
        await scenario.Host.WaitUntilReadyAsync(Token);
        Assert.AreSequenceEqual(
            ["0"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.trainings WHERE num_nonnulls(experiment_id, variant) > 0"));

        // With its typed number, its prices and its two models.
        var old = await scenario.ReadAsync<TrainingDto>("/trainings/1");
        Assert.AreEqual(("T1", -0.25m, -0.5m), (old.Name, old.WallPenalty, old.EnemyRewards!.WallPenalty));
        Assert.AreSequenceEqual([(2, true), (3, false)], old.Stages.Select(stage => (stage.EnemyCount, stage.IsEnemyCountTyped)));
        Assert.IsNull(old.Experiment);
        Assert.AreSequenceEqual(
            [1L, 1L], (await scenario.ReadAsync<ModelDto[]>("/models")).Where(model => model.Id != 3).Select(model => model.Id));

        var waiting = await PointsTraining.WaitForEndAsync(scenario, 3, Token);
        Assert.AreEqual(("Completed", true), (waiting.State, waiting.HasUsableModel));
        var (status, text, _) = await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Waiting"), Key);
        Assert.AreEqual((HttpStatusCode.OK, 3L), (status, JsonElement.Parse(text).GetProperty("id").GetInt64()), text);

        var trainings = await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings");
        Assert.AreSequenceEqual([3L, 2L, 1L], trainings.Items.Select(training => training.Id));
        Assert.IsTrue(trainings.Items.All(training => training.Experiment is null));
        Assert.AreEqual(0, (await scenario.ReadAsync<PagedListDto<ExperimentSummaryDto>>("/experiments")).Total);
    }

    private static byte[] ReadModel(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    /// <summary>All rows of the trainings as they are saved, without the two columns of this feature.</summary>
    private async Task<string[][]> ReadAsync(string database)
    {
        var rows = new List<string[]>();
        foreach (var table in Tables)
        {
            rows.Add(await PostgresServer.QueryAsync(
                database,
                $"SELECT (to_jsonb(saved) - ARRAY['experiment_id', 'variant'])::text FROM simulation.{table} AS saved ORDER BY 1",
                Token));
        }

        return [.. rows];
    }

    /// <summary>1 of both sides is completed, 2 has failed in its first stage, 3 waits.</summary>
    private static string Rows =>
        $"""
        INSERT INTO simulation.trainings (id, revision, request_key, name, normalized_name, seed, state, queue_position, created,
            started, ended, threshold_not_reached, actor_speed, block_share_percent, vision_radius, threshold_percent, learns,
            actor_brain, exit_reward, penalty, caught_penalty, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain,
            enemy_catch_reward, enemy_catch_bonus, enemy_exit_penalty, enemy_penalty, hero_learnings, enemy_learnings, enemy_way, enemy_value,
            wall_penalty, enemy_wall_penalty, failure_reason, failure_stage, failure_episodes, failure_time)
        VALUES
            (1, 7, 'first', 'T1', 'T1', 1, 3, 1, now(), now(), now(), false, 3, 20, 3, NULL, 4, NULL, 1, -1, -1, NULL, 3, 1, 3, NULL, 1, 0.2, -1, -1, 2, 2, 4, 3, -0.25, -0.5, NULL, NULL, NULL, NULL),
            (2, 2, NULL, 'T2', 'T2', 2, 4, 2, now(), now(), now(), false, 3, 20, 3, 30, 1, NULL, 1, -1, -1, 0, 5, 1, 5, 1, NULL, NULL, NULL, NULL, 0, NULL, 1, 0, 0, NULL, 3, 1, 50, now()),
            (3, 1, '{Key}', 'Waiting', 'WAITING', 5, 1, 3, now(), NULL, NULL, false, 3, 20, 3, 30, 1, NULL, 1, -1, -1, 0, 5, 1, 5, 1, NULL, NULL, NULL, NULL, 0, NULL, 1, 0, -0.01, NULL, NULL, NULL, NULL, NULL);
        SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 3);
        INSERT INTO simulation.training_stages (training_id, number, games, state, episodes, latest_episodes, latest_won,
            latest_won_steps, running_time, wanted_episodes, max_turns, width, height, with_enemies, latest_caught,
            typed_enemy_count, games_with_fewer_enemies)
        VALUES
            (1, 1, 8, 4, 100, 100, 40, 400, '1 s', 100, 3, 10, 10, true, 20, 2, 5),
            (1, 2, 8, 4, 100, 100, 50, 500, '1 s', 100, 3, 11, 11, true, 10, NULL, 0),
            (2, 1, 8, 2, 50, 50, 10, 100, '1 s', 100, 3, 10, 10, false, 0, NULL, NULL),
            (3, 1, 8, 1, 0, 0, 0, 0, '0', 100, 1, 10, 10, false, 0, NULL, NULL);
        INSERT INTO simulation.training_points (training_id, number, stage, running_ms, total_episodes, total_steps, episodes, exits,
            catches, turn_limits, steps, blocked_steps, enemy_steps, enemy_steps_blocked_by_enemy, walked_into_enemy)
        VALUES (1, 1, 1, 1000, 100, 2000, 100, 40, 20, 40, 2000, 7, 900, 3, 2), (1, 2, 2, 2000, 200, 4000, 100, 50, 10, 40, 2000, 6, 800, 2, 1);
        INSERT INTO simulation.trained_models (training_id, side, stage, input_version, onnx)
        SELECT 1, side, 2, 2, '\x{Convert.ToHexString(SavedModel)}' FROM (VALUES (1), (2)) AS sides (side);
        UPDATE simulation.trainings SET hero_model_stage = 2, enemy_model_stage = 2 WHERE id = 1;
        """;
}
