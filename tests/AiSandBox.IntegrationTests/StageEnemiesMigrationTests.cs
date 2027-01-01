using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0023, AC-7, AC-13, AC-19 and AC-27: a database from directly before the feature, migrated by the real runner and used by the
/// real Host. Its work has 9 enemies on 5x5 at the distance 3, where now at most 8 can be asked for.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class StageEnemiesMigrationTests
{
    private const long SeedOfTraining = 31;
    private const long SeedOfQueued = 32;
    private const long SeedOfStopped = 33;

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static readonly EnemySettingsDto Crowd = new() { Count = 9, Distance = 3, Speed = 1, VisionRadius = 3, Brain = "Random" };

    /// <summary>The request that has made the queued training, as the client sent it.</summary>
    private static readonly StartTrainingDto Training = new()
    {
        Name = "Waiting",
        Seed = SeedOfTraining,
        BlockSharePercent = 20,
        VisionRadius = 3,
        Enemies = Crowd,
        Stages =
        [
            new StartTrainingStageDto { Width = 5, Height = 5, Episodes = 100, MaxTurns = 3 },
            new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 3 },
        ],
    };

    /// <summary>The same of the queued series.</summary>
    private static readonly StartSeriesDto Series = new()
    {
        Episodes = 3, Seed = SeedOfQueued, Width = 5, Height = 5, BlockSharePercent = 20, MaxTurns = 5, Enemies = Crowd,
    };

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task WorkOfBeforeIsShownAndPlayedAlsoWhereItsEnemiesDoNotFit()
    {
        var database = await server.CreateDatabaseAsync(Token);
        foreach (var fixture in new[]
        {
            "schema-0014-enemies.sql", "schema-0014-sides.sql", "schema-0014-phases.sql", "schema-0019.sql", "schema-0021.sql",
        })
        {
            await PostgresServer.ExecuteAsync(database, SavedRows.ReadFixture(fixture), Token);
        }

        await PostgresServer.ExecuteAsync(database, Rows, Token);

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 3), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (number, game) => 1 + ((number + game) % 9)));
        await using var scenario = SeriesScenario.StartWithoutWaiting(database, Token, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(SeedOfTraining ^ 0x547261696E696E67, 40_000);
        scenario.Brain.Know(SeedOfQueued, 3);
        scenario.Brain.Know(SeedOfStopped, 3);
        await scenario.Host.WaitUntilReadyAsync(Token);

        await CheckOldTrainingsAsync(scenario);
        await CheckQueuedWorkAsync(scenario);
        await CheckStoppedSeriesAsync(scenario);
        await CheckStartsAsync(scenario);
    }

    /// <summary>AC-7 and AC-19: nothing typed, nothing counted, and a price only for the side that has learned.</summary>
    private static async Task CheckOldTrainingsAsync(SeriesScenario scenario)
    {
        var trainings = new List<TrainingDto>();
        for (var id = 1; id <= 3; id++)
        {
            trainings.Add(await scenario.ReadAsync<TrainingDto>($"/trainings/{id}"));
        }

        Assert.AreSequenceEqual(
            [
                ("Hero", 0m, null, "0 False -, 9 False -"),
                ("Enemies", null, 0m, "4 False -, 4 False -"),
                ("BothAtOnce", 0m, 0m, "2 False -, 9 False -"),
            ],
            trainings.Select(training => (
                training.Learns,
                training.WallPenalty,
                training.EnemyRewards?.WallPenalty,
                string.Join(", ", training.Stages.Select(
                    stage => $"{stage.EnemyCount} {stage.IsEnemyCountTyped} {stage.GamesWithFewerEnemies?.ToString(default(IFormatProvider)) ?? "-"}")))));
        Assert.AreSequenceEqual([false, true, true], trainings.Select(training => training.EnemyRewards is not null));
    }

    private async Task CheckQueuedWorkAsync(SeriesScenario scenario)
    {
        var training = await PointsTraining.WaitForEndAsync(scenario, 4, Token);
        Assert.AreEqual(("Completed", "FixedNumber", 9), (training.State, training.Enemies.Way, training.Enemies.Count));
        Assert.AreEqual((9, false, 9, false), (
            training.Stages[0].EnemyCount, training.Stages[0].IsEnemyCountTyped, training.Stages[1].EnemyCount, training.Stages[1].IsEnemyCountTyped));
        Assert.IsGreaterThanOrEqualTo(100L, training.Stages[0].Episodes);
        Assert.IsInRange(1, training.Stages[0].Episodes, training.Stages[0].GamesWithFewerEnemies!.Value);

        var series = await scenario.WaitForStateAsync(1, "Completed");
        Assert.AreEqual((3, 0, 9), (series.Won + series.Lost, series.Failed, series.Enemies.Count));
        Assert.IsNull(series.Recording);
        Assert.AreEqual("1, 2, 3", string.Join(", ", await scenario.GetSavedNumbersAsync(1)));
    }

    /// <summary>AC-27: it goes on with the setting off, and has recordings of two versions then.</summary>
    private static async Task CheckStoppedSeriesAsync(SeriesScenario scenario)
    {
        var series = await scenario.GetAsync(2);
        Assert.AreEqual(("Stopped", 9, false), (series.State, series.Enemies.Count, series.Recording!.WithProbabilities));

        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, "/2/resume"));
        series = await scenario.WaitForStateAsync(2, "Completed");

        Assert.AreEqual((3, 0, false), (series.Won + series.Lost, series.Failed, series.Recording!.WithProbabilities));
        Assert.AreSequenceEqual(
            ["1 3 f", "2 4 f", "3 4 f"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', number, format_version, strpos(body::text, 'probabilities') > 0)
                FROM simulation.recordings WHERE series_id = 2 ORDER BY number
                """));
        for (var number = 1; number <= 3; number++)
        {
            var recording = await scenario.ReadAsync<RecordingDto>($"/series/2/recordings/{number}");
            Assert.IsNotEmpty(recording.Body.Steps);
            Assert.IsTrue(recording.Body.Steps.All(step => step.Probabilities is null));
            Assert.HasCount(
                recording.Body.Steps.Count,
                (await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"/series/2/recordings/{number}/steps?take=100")).Items);
        }
    }

    /// <summary>AC-13: the key of a request is looked up before its settings are checked; the same as new work is refused.</summary>
    private static async Task CheckStartsAsync(SeriesScenario scenario)
    {
        const string counts = """
            SELECT concat_ws(' ', (SELECT count(*) FROM simulation.series), (SELECT count(*) FROM simulation.trainings),
                (SELECT count(*) FROM simulation.presets))
            """;
        var before = await scenario.QueryAsync(counts);
        var preset = (await scenario.ReadAsync<PresetDto[]>("/presets")).Single(item => item.Name == "Crowded");
        Assert.AreEqual((9, 3, 5, 5), (preset.Enemies.Count, preset.Enemies.Distance, preset.Width, preset.Height));

        foreach (var (path, body, key, id) in new (string, object, string, long)[]
        {
            ("/series", Series, "key-of-series", 1), ("/trainings", Training, "key-of-training", 4),
        })
        {
            var (status, text, _) = await scenario.PostAsync(path, body, key);
            Assert.AreEqual((HttpStatusCode.OK, id), (status, JsonElement.Parse(text).GetProperty("id").GetInt64()), text);
            await AssertRefusedAsync(path, body, "another-key");
            await AssertRefusedAsync(path, body, null);
        }

        await AssertRefusedAsync(
            "/presets",
            new SavePresetDto { Name = "Again", Width = 5, Height = 5, BlockSharePercent = 20, Enemies = Crowd },
            null);
        Assert.AreSequenceEqual(before, await scenario.QueryAsync(counts));

        async Task AssertRefusedAsync(string path, object body, string? key)
        {
            var (status, text, code) = await scenario.PostAsync(path, body, key);
            Assert.AreEqual((HttpStatusCode.BadRequest, "InvalidEpisodeSetup"), (status, code), $"{path}: {text}");
            Assert.AreEqual("enemies.count", JsonElement.Parse(text).GetProperty("errors").EnumerateObject().Single().Name);
        }
    }

    /// <summary>
    /// Trainings: 1 of the hero, 2 of the enemies and 3 of both are completed, 4 waits. Series: 1 waits, 2 is stopped after one
    /// recorded episode of three.
    /// </summary>
    private static string Rows =>
        $"""
        INSERT INTO simulation.trainings (id, revision, request_key, name, normalized_name, seed, state, queue_position, created,
            started, ended, threshold_not_reached, actor_speed, block_share_percent, vision_radius, threshold_percent, learns,
            actor_brain, exit_reward, penalty, caught_penalty, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain,
            enemy_catch_reward, enemy_catch_bonus, enemy_exit_penalty, enemy_penalty, hero_learnings, enemy_learnings, enemy_way, enemy_value)
        VALUES
            (1, 3, NULL, 'T1', 'T1', 1, 3, 1, now(), now(), now(), false, 3, 20, 3, 30, 1, NULL, 1, -1, -1, 9, 3, 1, 3, 1, NULL, NULL, NULL, NULL, 2, NULL, 1, 9),
            (2, 3, NULL, 'T2', 'T2', 1, 3, 2, now(), now(), now(), false, 3, 20, 3, 30, 2, 1, NULL, NULL, NULL, 4, 3, 1, 3, NULL, 1, 0.2, -1, -1, NULL, 2, 1, 4),
            (3, 3, NULL, 'T3', 'T3', 1, 3, 3, now(), now(), now(), false, 3, 20, 3, NULL, 4, NULL, 1, -1, -1, NULL, 3, 1, 3, NULL, 1, 0.2, -1, -1, 2, 2, 4, 3),
            (4, 1, 'key-of-training', 'Waiting', 'WAITING', {SeedOfTraining}, 1, 4, now(), NULL, NULL, false, 3, 20, 3, 1, 1, NULL, 1, -1, -1, 9, 3, 1, 3, 1, NULL, NULL, NULL, NULL, 0, NULL, 1, 9);
        SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 4);
        INSERT INTO simulation.training_stages (training_id, number, games, state, episodes, latest_episodes, latest_won,
            latest_won_steps, running_time, wanted_episodes, max_turns, width, height, with_enemies, latest_caught)
        SELECT id, number, 8, CASE WHEN id = 4 THEN 1 ELSE 4 END, CASE WHEN id = 4 THEN 0 ELSE 100 END, CASE WHEN id = 4 THEN 0 ELSE 100 END,
            0, 0, '1 s', 100, 3, size, size, (id, number) <> (1, 1), 0
        FROM (VALUES (1, 1, 10), (1, 2, 5), (2, 1, 10), (2, 2, 20), (3, 1, 7), (3, 2, 30), (4, 1, 5), (4, 2, 10)) AS stage (id, number, size);
        INSERT INTO simulation.series (id, seed, request_key, used_threads, state, queue_position, won, lost, failed, running_time,
            latest_run_episodes, latest_run_time, created, first_started, actor_brain, actor_speed, episodes, max_turns,
            map_block_share_percent, map_height, map_width, vision_radius, map_enemy_count, map_enemy_distance, enemy_speed,
            enemy_vision_radius, enemy_brain, enemy_way, enemy_value, recording_maximum)
        VALUES
            (1, {SeedOfQueued}, 'key-of-series', NULL, 1, 5, 0, 0, 0, '0', 0, '0', now(), NULL, 1, 3, 3, 5, 20, 5, 5, 5, 9, 3, 1, 3, 1, 1, 9, NULL),
            (2, {SeedOfStopped}, NULL, 1, 3, 6, 0, 1, 0, '1 s', 1, '1 s', now(), now(), 1, 2, 3, 5, 20, 5, 5, 5, 9, 3, 1, 3, 1, 1, 9, 100);
        SELECT setval(pg_get_serial_sequence('simulation.series', 'id'), 2);
        INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps, shortest_path, caught_by)
        VALUES (2, 1, 3, 2, 4, 8, 1, 4, 9);
        INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
        VALUES (2, 1, 3, now(), '{SavedRows.ReadFixture("recording-v3.json")}');
        INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, max_turns, map_block_share_percent, map_height,
            map_width, vision_radius, map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain, enemy_way, enemy_value)
        VALUES ('Crowded', 'CROWDED', 1, 3, 7, 20, 5, 5, 5, 9, 3, 1, 3, 1, 1, 9);
        """;
}
