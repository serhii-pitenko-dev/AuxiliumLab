using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0019, AC-17: a database from before the points, with trainings of every mode that wait, were running and have ended.
/// Migrated by the real runner and used by the real Host.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingPointsMigrationTests
{
    /// <summary>With xmin: the migration must not write any row.</summary>
    private static readonly string[] OldRows =
    [
        .. new[]
        {
            "trainings", "training_stages", "trained_models", "series", "presets", "episode_results",
        }.Select(table => $"SELECT concat_ws(' ', to_jsonb(item), xmin) FROM simulation.{table} item ORDER BY 1"),
    ];

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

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
    public async Task OldTrainingsStayWithoutPointsAndQueuedOnesGetThem()
    {
        var database = await server.CreateDatabaseAsync(Token);
        foreach (var script in new[] { "enemies", "sides" })
        {
            await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture($"schema-0014-{script}.sql"), Token);
        }

        // The rows of the state before, and then a training of both sides, which that state did not know.
        await PostgresServer.ExecuteAsync(database, TrainingPhasesMigrationTests.GetRows(), Token);
        await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture("schema-0014-phases.sql"), Token);
        await PostgresServer.ExecuteAsync(
            database,
            """
            INSERT INTO simulation.trainings (id, revision, name, normalized_name, seed, state, queue_position, created,
                threshold_not_reached, actor_speed, block_share_percent, exit_reward, penalty, vision_radius, learns,
                learnings_per_phase, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius, caught_penalty,
                enemy_catch_reward, enemy_catch_bonus, enemy_exit_penalty, enemy_penalty, hero_learnings, enemy_learnings)
            VALUES (7, 1, 'T7', 'T7', 5, 1, 22, now(), false, 3, 0, 1, -0.5, 3, 3, 1, 2, 4, 1, 3, -2, 1, 0.2, -1, -1, 0, 0);
            INSERT INTO simulation.training_stages (training_id, number, games, state, episodes, latest_episodes, latest_won,
                latest_won_steps, running_time, wanted_episodes, max_turns, width, height, with_enemies, latest_caught)
            VALUES (7, 1, 8, 1, 0, 0, 0, 0, '0', 100, 2, 10, 10, true, 0);
            SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 7);
            """,
            Token);
        var before = await ReadAsync();
        Assert.AreSequenceEqual([7, 13, 4, 2, 2, 2], before.Select(rows => rows.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 1), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        foreach (var (rows, expected, actual) in OldRows.Zip(before, await ReadAsync()))
        {
            Assert.AreSequenceEqual(expected, actual, rows);
        }

        Assert.AreSequenceEqual(
            ["0"], await PostgresServer.QueryAsync(database, "SELECT count(*)::text FROM simulation.training_points", Token));

        var isOpen = new TaskCompletionSource();
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, game) => 1 + game, async _ =>
        {
            await isOpen.Task;
            return false;
        }));
        await using var scenario = SeriesScenario.StartWithoutWaiting(
            database, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 1000);
        await scenario.Host.WaitUntilReadyAsync(Token);

        // Nobody has points yet: 1 has begun and waits for the trainer.
        Assert.AreSequenceEqual([0, 0, 0, 0, 0, 0, 0], (await ListAsync(scenario)).Select(training => training.Points));
        foreach (var id in Enumerable.Range(1, 7))
        {
            Assert.IsEmpty(await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{id}/points"));
        }

        isOpen.SetResult();
        foreach (var (id, sides) in new[] { (1, "Hero"), (2, "Enemy"), (7, "Hero Enemy") })
        {
            TrainingDto training = null!;
            await SeriesHost.WaitUntilAsync(
                async () =>
                {
                    training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                    return (training.Ended is not null, $"Last seen: {training}");
                },
                Token);
            Assert.AreEqual("Completed", training.State, $"Training {id}");

            // The script learns once, at the end of every stage.
            var points = await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{id}/points");
            Assert.AreSequenceEqual(
                training.Stages.Select(stage => (stage.Number, stage.Number, stage.Episodes)),
                points.Select(point => (point.Number, point.Stage, point.Episodes)));
            Assert.IsTrue(points.All(point => string.Join(' ', point.Sides.Select(side => side.Side)) == sides
                && point.Sides.All(side => side is { Randomness: 0.5, Prediction: 0.25 })));
        }

        Assert.AreSequenceEqual(
            [(1L, 2), (2L, 2), (3L, 0), (4L, 0), (5L, 0), (6L, 0), (7L, 1)],
            (await ListAsync(scenario)).Select(training => (training.Id, training.Points)));

        async Task<string[][]> ReadAsync()
        {
            var tables = new List<string[]>();
            foreach (var rows in OldRows)
            {
                tables.Add(await PostgresServer.QueryAsync(database, rows, Token));
            }

            return [.. tables];
        }
    }

    private static async Task<IEnumerable<TrainingSummaryDto>> ListAsync(SeriesScenario scenario) =>
        (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Items.OrderBy(training => training.Id);
}
