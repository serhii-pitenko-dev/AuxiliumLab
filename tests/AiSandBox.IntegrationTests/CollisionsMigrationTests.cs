using System.Net;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0021, AC-23: a database from before collisions were counted, migrated by the real runner and used by the real Host. Old rows
/// have no value, not 0; what is played now has all of them, also in a series or a training that is older.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CollisionsMigrationTests
{
    private const long SeedOfTrainings = 5 ^ 0x547261696E696E67;
    private const long SeedWithCatches = 41;
    private const long SeedWithoutCatches = 42;

    /// <summary>
    /// The hero sees the cells next to it:
    /// <code>
    /// 1 . A 2 . E
    /// . . . . . .
    /// </code>
    /// </summary>
    private const string Map = """
        {"width":6,"height":2,"objects":[{"id":1,"kind":"actor","x":2,"y":1},{"id":2,"kind":"exit","x":5,"y":1},
        {"id":20,"kind":"enemy","x":0,"y":1},{"id":30,"kind":"enemy","x":3,"y":1}]}
        """;

    /// <summary>With xmin: the migration does not write these rows.</summary>
    private static readonly string[] OldRows =
    [
        $"SELECT concat_ws(' ', to_jsonb(item) - '{{{SavedRows.CollisionsOfResults}}}'::text[], xmin) FROM simulation.episode_results item ORDER BY series_id, number",
        $"SELECT concat_ws(' ', to_jsonb(item) - '{{{SavedRows.LaterColumnsOfStages}}}'::text[], xmin) FROM simulation.training_stages item ORDER BY training_id, number",
        "SELECT concat_ws(' ', to_jsonb(item) - '{blocked_steps,walked_into_enemy,enemy_steps,enemy_steps_blocked_by_enemy}'::text[], xmin) FROM simulation.training_points item ORDER BY training_id, number",
    ];

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task OnlyWhatIsPlayedAfterTheMigrationHasCollisions()
    {
        var database = await server.CreateDatabaseAsync(Token);
        await ExecuteAsync(SavedRows.ReadFixture("schema-0014-enemies.sql"));
        await ExecuteAsync(SavedRows.ReadFixture("schema-0014-sides.sql"));
        await ExecuteAsync(TrainingPhasesMigrationTests.GetRows());
        await ExecuteAsync(SavedRows.ReadFixture("schema-0014-phases.sql"));
        await ExecuteAsync(SavedRows.ReadFixture("schema-0019.sql"));
        await ExecuteAsync(MoreRows);
        var before = await ReadOldRowsAsync();
        Assert.AreSequenceEqual([5, 12, 1], before.Select(rows => rows.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual(0, run.ExitCode, run.Output);
        foreach (var (expected, actual) in before.Zip(await ReadOldRowsAsync()))
        {
            Assert.AreSequenceEqual(expected, actual);
        }

        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, game) => 1 + game));
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(SeedOfTrainings, 1000);
        scenario.Brain.Know(SeedWithCatches, 4);
        scenario.Brain.Know(SeedWithoutCatches, 2);
        scenario.Brain.Plays = Play;
        await scenario.Host.WaitUntilReadyAsync(Token);

        foreach (var id in new[] { 1, 3, 4 })
        {
            var old = await ReadFiguresAsync(id);
            Assert.AreEqual((null, null, 0), (old.WalkedIntoEnemy, old.EnemiesInEachOthersWay, old.EpisodesWithCollisions), $"{id}");
            Assert.IsNotNull(old.BlockedSteps.Value, "It was counted before.");
        }

        foreach (var stage in (await ReadTrainingAsync(4)).Stages)
        {
            Assert.AreEqual((null, null, null), (stage.BlockedSteps, stage.WalkedIntoEnemy, stage.EnemiesInEachOthersWay));
            Assert.IsNotNull(stage.FoundExitRate);
        }

        var point = (await scenario.ReadAsync<TrainingPointDto[]>("/trainings/4/points")).Single();
        Assert.AreEqual((null, 77L), (point.Collisions, point.Steps));

        // 2 old and 2 new caught episodes; 100 old and 4 new steps of enemies.
        var figures = await ResumeAsync(3);
        Assert.AreEqual((4, 2), (figures.Series.Lost, figures.EpisodesWithCollisions));
        Assert.AreEqual(4, figures.Losses.Single(loss => loss.Outcome == "Caught").Episodes);
        Assert.AreEqual((new CountedShareDto(1, 2), new CountedShareDto(1, 4)), (figures.WalkedIntoEnemy, figures.EnemiesInEachOthersWay));
        Assert.AreEqual(new CountedShareDto(5, 22), figures.BlockedSteps, "All episodes have it.");

        // The only caught episode is old. The new one has steps of enemies that nobody blocked, which is 0.
        figures = await ResumeAsync(4);
        Assert.AreEqual((new CountedShareDto(0, 0), new CountedShareDto(0, 2)), (figures.WalkedIntoEnemy, figures.EnemiesInEachOthersWay));
        Assert.AreEqual((null, 0.0), (figures.WalkedIntoEnemy!.Value, figures.EnemiesInEachOthersWay!.Value));

        // The ended one is as before, and the queued trainings have everything from their start on.
        Assert.IsNull((await ReadFiguresAsync(1)).WalkedIntoEnemy);
        foreach (var id in new[] { 1, 2 })
        {
            TrainingDto training = null!;
            await SeriesHost.WaitUntilAsync(
                async () =>
                {
                    training = await ReadTrainingAsync(id);
                    return (training.Ended is not null, $"Last seen: {training}");
                },
                Token);
            Assert.AreEqual("Completed", training.State);
            var played = training.Stages.Where(stage => stage.Episodes > 0).ToList();
            Assert.IsNotEmpty(played);
            Assert.IsTrue(played.All(stage =>
                stage is { BlockedSteps.Of: > 0, WalkedIntoEnemy: not null } && stage.EnemiesInEachOthersWay!.Of > 0 == stage.WithEnemies));
            var points = await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{id}/points");
            Assert.AreSequenceEqual(played.Select(stage => stage.Number), points.Select(item => item.Stage).Distinct());
            foreach (var stage in played)
            {
                // Fewer than 1,000 episodes, so the points have the same ones.
                var ofStage = points.Where(item => item.Stage == stage.Number).ToList();
                Assert.AreEqual(
                    (stage.BlockedSteps, stage.WalkedIntoEnemy!.Count, stage.EnemiesInEachOthersWay),
                    (new CountedShareDto(ofStage.Sum(item => item.Collisions!.BlockedSteps), ofStage.Sum(item => item.Steps)),
                        ofStage.Sum(item => item.Collisions!.WalkedIntoEnemy),
                        new CountedShareDto(
                            ofStage.Sum(item => item.Collisions!.EnemyStepsBlockedByEnemy), ofStage.Sum(item => item.Collisions!.EnemySteps))));
            }
        }

        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, Token);

        Task<TrainingDto> ReadTrainingAsync(int id) => scenario.ReadAsync<TrainingDto>($"/trainings/{id}");

        async Task<SeriesFiguresDto> ReadFiguresAsync(int id) =>
            (await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={id}")).Series.Single();

        async Task<SeriesFiguresDto> ResumeAsync(int id)
        {
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
            await scenario.WaitForStateAsync(id, "Completed");
            return await ReadFiguresAsync(id);
        }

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

    /// <summary>
    /// Episode 3: the hero enters the cell of enemy 2. Episode 4: it stays, and enemy 1 goes around it, tries to enter the cell of
    /// enemy 2 and then catches the hero. In the other series all stay.
    /// </summary>
    private static ActorAction? Play(EpisodeKey key, int step) => (key.SeriesSeed, key.Number, step) switch
    {
        (SeedWithCatches, 3, 1) => ActorAction.Right,
        (SeedWithCatches, 4, 2) => ActorAction.Right,
        (SeedWithCatches, 4, 3) => ActorAction.DownRight,
        (SeedWithCatches, 4, 4) => ActorAction.UpRight,
        (SeedWithCatches, 4, 5) => ActorAction.Up,
        (SeedWithCatches or SeedWithoutCatches, _, _) => ActorAction.Stay,
        _ => null,
    };

    /// <summary>Two stopped series on a ready map: 3 with two of four episodes, 4 with one of two. Training 4 has a point.</summary>
    private static string MoreRows =>
        $"""
        INSERT INTO simulation.series (id, seed, used_threads, state, queue_position, won, lost, failed, running_time,
            latest_run_episodes, latest_run_time, created, first_started, actor_brain, actor_speed, episodes, max_turns,
            vision_radius, ready_map_width, ready_map_height, ready_map_enemy_count, enemy_speed, enemy_vision_radius, enemy_brain)
        VALUES
            (3, {SeedWithCatches}, 1, 3, 23, 0, 2, 0, '1 s', 2, '1 s', now(), now(), 1, 3, 4, 1, 1, 6, 2, 2, 4, 3, 1),
            (4, {SeedWithoutCatches}, 1, 3, 24, 0, 1, 0, '1 s', 1, '1 s', now(), now(), 1, 3, 2, 1, 1, 6, 2, 2, 4, 3, 1);
        SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 4);
        INSERT INTO simulation.ready_maps (series_id, format_version, body) VALUES (3, 2, '{Map}'), (4, 2, '{Map}');
        INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path,
            caught_by)
        VALUES (3, 1, 3, 1, 10, 60, 5, 3, 20), (3, 2, 3, 1, 10, 60, 0, 3, 30), (4, 1, 3, 1, 10, 60, 5, 3, 20);
        INSERT INTO simulation.training_points (training_id, number, stage, running_ms, total_episodes, total_steps, episodes, exits,
            catches, turn_limits, steps, enemy_reward_episodes, enemy_reward_sum)
        VALUES (4, 1, 1, 5, 9, 77, 9, 3, 3, 3, 77, 9, 1.5);
        """;
}
