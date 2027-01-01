using System.Collections.Concurrent;
using System.Net;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Tests.Shared;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0021, AC-33: a database from directly before the ways to set the enemies, migrated by the real runner and used by the real
/// Host. What had a number still plays with it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EnemyWaysMigrationTests
{
    private const long SeedOfTraining = 6;
    private const long SeedOfSeries = 23;

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task EverythingKeepsItsNumberAsAFixedOneAndPlaysWithIt()
    {
        var database = await server.CreateDatabaseAsync(Token);
        await ExecuteAsync(SavedRows.ReadFixture("schema-0014-enemies.sql"));
        await ExecuteAsync(SavedRows.ReadFixture("schema-0014-sides.sql"));
        await ExecuteAsync(TrainingPhasesMigrationTests.GetRows());
        await ExecuteAsync(SavedRows.ReadFixture("schema-0014-phases.sql"));
        await ExecuteAsync(SavedRows.ReadFixture("schema-0019.sql"));
        await ExecuteAsync(MoreRows);

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 4), (run.ExitCode, run.GetApplied("Simulation")), run.Output);

        // The answers of Host have only the number, so a wrong value would not be seen there.
        Assert.AreSequenceEqual(
            ["presets 0", "presets 2", "series 2", "series 2", "series 4", "series 5", "trainings 0", "trainings 2", "trainings 2",
                "trainings 2", "trainings 2", "trainings 2", "trainings 3"],
            await PostgresServer.QueryAsync(
                database,
                """
                SELECT concat_ws(' ', name, value::integer) FROM (
                    SELECT 'trainings' AS name, enemy_way AS way, enemy_value AS value, enemy_count AS number FROM simulation.trainings
                    UNION ALL SELECT 'series', enemy_way, enemy_value, map_enemy_count FROM simulation.series
                    UNION ALL SELECT 'presets', enemy_way, enemy_value, map_enemy_count FROM simulation.presets) item
                WHERE way = 1 AND value = number ORDER BY name, value
                """,
                Token));

        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, game) => 1 + game));
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 1000);
        scenario.Brain.Know(SeedOfTraining ^ 0x547261696E696E67, 1000);
        scenario.Brain.Know(SeedOfSeries, 3);

        // The heroes of the added training and series see the whole map. Enemies see only a part of it, so the most is the number.
        var seen = new ConcurrentDictionary<(EpisodeKey Episode, int Width), int>();
        scenario.Brain.Observes = (key, observation) => seen.AddOrUpdate(
            (key, observation.GridWidth), Count(observation), (_, before) => Math.Max(before, Count(observation)));
        await scenario.Host.WaitUntilReadyAsync(Token);

        var trainings = (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Items.Select(training => training.Id);
        Assert.AreSequenceEqual([7L, 6, 5, 4, 3, 2, 1], trainings);
        await SeriesHost.WaitUntilAsync(
            async () => ((await ReadTrainingAsync(7)).Ended is not null, "The queued training has not ended."), Token);
        for (var id = 1; id <= 7; id++)
        {
            var training = await ReadTrainingAsync(id);
            var number = id switch { 6 => 0, 7 => 3, _ => 2 };
            Assert.AreEqual(("FixedNumber", null, number), (training.Enemies.Way, training.Enemies.Value, training.Enemies.Count), $"{id}");
            Assert.IsTrue(training.Stages.All(stage => stage.EnemyCount == (stage.WithEnemies ? number : 0)), $"{id}");

            // Spec 0023, requirement 10: the price of a hit is 0 for a side that learns, and the other side still has no rewards.
            var (heroLearns, enemiesLearn) = (training.Learns != "Enemies", training.Learns != "Hero");
            Assert.AreEqual(
                (heroLearns, heroLearns ? 0m : (decimal?)null, enemiesLearn, enemiesLearn ? 0m : (decimal?)null),
                (training.Penalty is not null, training.WallPenalty, training.EnemyRewards is not null, training.EnemyRewards?.WallPenalty),
                $"{id}");
        }

        Assert.AreEqual("Completed", (await ReadTrainingAsync(7)).State);
        var ofTraining = seen.Where(item => item.Key.Episode.SeriesSeed == (SeedOfTraining ^ 0x547261696E696E67)).ToArray();
        Assert.AreSequenceEqual([10, 20, 30], ofTraining.Select(item => item.Key.Width).Distinct().Order());
        Assert.IsTrue(ofTraining.All(item => item.Value == 3), string.Join(' ', ofTraining.Select(item => item.Value)));

        // One of three episodes was played before the migration.
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/3/resume"));
        var series = await scenario.WaitForStateAsync(3, "Completed");
        Assert.AreEqual((3, 0), (series.Done, series.Failed));
        Assert.AreSequenceEqual(
            [(2, 4), (3, 4)],
            seen.Where(item => item.Key.Episode.SeriesSeed == SeedOfSeries).Select(item => (item.Key.Episode.Number, item.Value)).Order());

        foreach (var (id, number) in new[] { (1, 2), (2, 2), (3, 4), (4, 5) })
        {
            var enemies = (await scenario.GetAsync(id)).Enemies;
            Assert.AreEqual(("FixedNumber", null, number), (enemies.Way, enemies.Value, enemies.Count), $"{id}");
        }

        var liveRuns = await scenario.ReadAsync<PagedListDto<SeriesDto>>("/series?origin=LiveRun");
        Assert.AreEqual(4, liveRuns.Items.Single().Id);
        var presets = await scenario.ReadAsync<PresetDto[]>("/presets");
        Assert.AreSequenceEqual(
            [("both", "FixedNumber", null, 2), ("Default", "FixedNumber", null, 0)],
            presets.OrderBy(preset => preset.Name, StringComparer.OrdinalIgnoreCase)
                .Select(preset => (preset.Name, preset.Enemies.Way, preset.Enemies.Value, preset.Enemies.Count)));

        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, Token);

        Task<TrainingDto> ReadTrainingAsync(int id) => scenario.ReadAsync<TrainingDto>($"/trainings/{id}");

        static int Count(Observation observation) =>
            observation.VisibleCells.Sum(cell => cell.Objects.Count(item => item.Kind == GridObjectKind.Enemy));
    }

    /// <summary>
    /// Training 7 of the enemies waits, with 3 of them on three sizes. Series 3 is stopped after one of three episodes and has 4
    /// enemies, 4 is a saved live run with 5.
    /// </summary>
    private static string MoreRows =>
        $"""
        INSERT INTO simulation.trainings (id, revision, name, normalized_name, seed, state, queue_position, created,
            threshold_not_reached, actor_speed, block_share_percent, vision_radius, threshold_percent, learns, actor_brain,
            enemy_count, enemy_distance, enemy_speed, enemy_vision_radius, enemy_catch_reward, enemy_catch_bonus,
            enemy_exit_penalty, enemy_penalty, enemy_learnings)
        VALUES (7, 1, 'T7', 'T7', {SeedOfTraining}, 1, 22, now(), false, 3, 0, -1, 1, 2, 1, 3, 4, 1, 3, 1, 0.2, -1, -1, 0);
        INSERT INTO simulation.training_stages (training_id, number, games, state, episodes, latest_episodes, latest_won,
            latest_won_steps, running_time, wanted_episodes, max_turns, width, height, with_enemies, latest_caught)
        SELECT 7, number, 8, 1, 0, 0, 0, 0, '0', 100, 30, 10 * number, 10 * number, true, 0 FROM generate_series(1, 3) number;
        SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 7);
        INSERT INTO simulation.series (id, seed, request_key, used_threads, state, queue_position, won, lost, failed, running_time,
            latest_run_episodes, latest_run_time, created, first_started, ended, actor_brain, actor_speed, episodes, max_turns,
            map_block_share_percent, map_height, map_width, vision_radius, map_enemy_count, map_enemy_distance, enemy_speed,
            enemy_vision_radius, enemy_brain)
        VALUES
            (3, {SeedOfSeries}, NULL, 1, 3, 23, 0, 1, 0, '1 s', 1, '1 s', now(), now(), NULL, 1, 3, 3, 5, 0, 20, 20, -1, 4, 3, 1, 3, 1),
            (4, 24, 'live:{Guid.NewGuid()}', 1, 5, 24, 0, 1, 0, '1 s', 1, '1 s', now(), now(), now(), 1, 3, 1, 5, 0, 20, 20, 5, 5, 3, 1, 3, 1);
        SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 4);
        INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps)
        VALUES (3, 1, 2, 5, 15, 35, 0), (4, 1, 2, 5, 15, 40, 0);
        """;
}
