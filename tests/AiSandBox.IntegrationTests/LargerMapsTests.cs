using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using Aisandbox.Training.V1;

namespace AiSandBox.IntegrationTests;

/// <summary>Spec 0015 with the real database: maps of 150x100, stages of any size, and a database of the version before.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LargerMapsTests
{
    /// <summary>The numbers of the actions in the protocol.</summary>
    private const int Up = 1;
    private const int Right = 4;
    private const int Stay = 5;
    private const int DownRight = 9;

    /// <summary>Of the model that the trainer returns.</summary>
    private const int Radius = 3;
    private const string OldKey = "old-key";

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-r3.onnx"));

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

    /// <summary>
    /// AC-4: GoRight on 100 maps of 150x100. Every recording is read in pages, and the position before every step is the one that
    /// the steps before it give; then it is read again from the middle.
    /// </summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(20)]
    [DataRow(50)]
    public async Task GoRightPlaysOnTheLargestMapsAndItsRecordingsHaveEveryPosition(int share)
    {
        const int episodes = 100;
        const int maxTurns = 3000;
        await using var scenario = await SeriesScenario.StartAsync(server, Token);
        var series = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = episodes,
            Seed = 15 + share,
            Width = 150,
            Height = 100,
            BlockSharePercent = share,
            MaxTurns = maxTurns,
            Brain = "GoRight",
            Recording = new RecordingSettingsDto(),
        });
        Assert.AreEqual((150, 100, episodes, 0, episodes),
            (series.Width, series.Height, series.Won + series.Lost, series.Failed, series.Recordings));
        var items = (await scenario.ReadAsync<RecordingListDto>($"/series/{series.Id}/recordings")).Items;
        TestContext.WriteLine($"Won {series.Won}, steps up to {items.Max(item => item.Steps)}");
        Assert.IsGreaterThan(0, series.Won);

        var numbers = new ConcurrentBag<int>();
        await Parallel.ForAsync(1, episodes + 1, Token, async (number, _) =>
        {
            var path = $"/series/{series.Id}/recordings/{number}";
            var summary = (await scenario.ReadAsync<RecordingDto>(path)).Summary;
            Assert.IsTrue(summary.Outcome == "ExitReached" || summary.Turns == maxTurns, $"Episode {number}");
            var start = await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step=0");
            Assert.AreEqual((150, 100), (start.Width, start.Height));

            var positions = new List<(int X, int Y)> { FindActor(start) };
            while (positions.Count <= summary.Steps)
            {
                await ReadPageAsync(positions.Count);
            }

            // The last position is the exit when it was reached.
            var exit = start.Objects.Single(item => item.Kind == "exit");
            Assert.AreEqual(summary.Outcome == "ExitReached", positions[^1] == (exit.X!.Value, exit.Y!.Value), $"Episode {number}");

            // A jump to the end, and back to the middle and the start.
            foreach (var step in new[] { summary.Steps, summary.Steps / 2, 1, 0 })
            {
                var state = await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step={step}");
                Assert.AreEqual(positions[step], FindActor(state), $"Episode {number}, state after step {step}");
                if (step < summary.Steps)
                {
                    await ReadPageAsync(step + 1);
                }
            }

            numbers.Add(number);

            // Adds the positions that are not known yet and compares the others.
            async Task ReadPageAsync(int from)
            {
                var page = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps?from={from}&take=100");
                Assert.AreEqual((summary.Steps, Math.Min(100, summary.Steps - from + 1)), (page.Total, page.Items.Count));
                foreach (var (index, step) in page.Items.Index())
                {
                    var place = $"Episode {number}, step {step.Number}";
                    Assert.AreEqual(from + index, step.Number, place);
                    var before = positions[step.Number - 1];
                    Assert.AreEqual(before, (step.ActorPosition.X, step.ActorPosition.Y), place);
                    var after = step.Changes.SingleOrDefault(change => change.Id == step.Actor) is { } change
                        ? (change.To.X, change.To.Y)
                        : before;
                    Assert.AreEqual(step.Result == "moved" ? Move(before, step.Action) : before, after, place);
                    Assert.IsTrue(after is { Item1: >= 0 and < 150, Item2: >= 0 and < 100 }, place);
                    if (positions.Count == step.Number)
                    {
                        positions.Add(after);
                    }

                    Assert.AreEqual(positions[step.Number], after, place);
                }
            }
        });
        Assert.HasCount(episodes, numbers);

        static (int X, int Y) FindActor(ViewedMapDto map)
        {
            var actor = map.Objects.Single(item => item.Kind == "actor");
            return (actor.X!.Value, actor.Y!.Value);
        }

        static (int X, int Y) Move((int X, int Y) from, string action) => (
            from.X + (action.Contains("right", StringComparison.Ordinal) ? 1 : action.Contains("left", StringComparison.Ordinal) ? -1 : 0),
            from.Y + (action.StartsWith("up", StringComparison.Ordinal) ? 1 : action.StartsWith("down", StringComparison.Ordinal) ? -1 : 0));
    }

    /// <summary>AC-7. The sizes are read from the inputs that the trainer gets.</summary>
    [TestMethod]
    public async Task StagesArePlayedInTheirOrderWithResultsOfTheirOwn()
    {
        var player = new Player(stage => stage != 2);
        await using var trainer = await ScriptedTrainer.StartAsync(player.PlayAsync);
        await using var scenario = await StartAsync(trainer);
        var (id, _) = await StartTrainingAsync(scenario, Create(thresholdPercent: 1, (20, 20), (50, 10), (20, 20)));

        var training = await WaitForEndAsync(scenario, id);

        Assert.AreEqual(("Completed", false), (training.State, training.ThresholdNotReached));
        Assert.AreSequenceEqual([(20, 20), (50, 10), (20, 20)], player.Sizes);
        Assert.AreSequenceEqual([(20, 20), (50, 10), (20, 20)], training.Stages.Select(stage => (stage.Width, stage.Height)));
        Assert.AreSequenceEqual(["Reached", "NotReached", "Reached"], training.Stages.Select(stage => stage.State));
        Assert.AreSequenceEqual([1d, 0d, 1d], training.Stages.Select(stage => stage.FoundExitRate!.Value));

        // Two stages with one size have two results.
        Assert.AreSequenceEqual(player.Episodes, training.Stages.Select(stage => stage.Episodes));
        Assert.AreNotEqual(training.Stages[0].AverageWonSteps, training.Stages[2].AverageWonSteps);
        await AssertIsTheSameAfterARestartAsync(scenario, id);
    }

    /// <summary>AC-7: only two stages below the threshold in a row end the training, whatever their sizes are.</summary>
    [TestMethod]
    [DataRow("-+--", "NotReached Reached NotReached NotReached")]
    [DataRow("--++", "NotReached NotReached Waiting Waiting")]
    public async Task TwoStagesBelowTheThresholdEndTheTraining(string plays, string states)
    {
        var player = new Player(stage => plays[stage - 1] == '+');
        await using var trainer = await ScriptedTrainer.StartAsync(player.PlayAsync);
        await using var scenario = await StartAsync(trainer);
        var (id, _) = await StartTrainingAsync(
            scenario, Create(thresholdPercent: 80, (10, 10), (10, 10), (10, 10), (10, 10)));

        var training = await WaitForEndAsync(scenario, id);

        Assert.AreEqual(("Completed", true), (training.State, training.ThresholdNotReached));
        Assert.AreEqual(states, string.Join(' ', training.Stages.Select(stage => stage.State)));
        await AssertIsTheSameAfterARestartAsync(scenario, id);
    }

    /// <summary>
    /// AC-8. Training 1 waits with ten stages, 2 has failed and has a model, 3 was running, 4 is completed and has a request key.
    /// </summary>
    [TestMethod]
    public async Task TrainingsOfTheVersionBeforeStayAndGoOn()
    {
        var database = await server.CreateDatabaseAsync(Token);
        await ExecuteAsync(SavedRows.ReadFixture("schema-0013.sql"));
        await ExecuteAsync(
            $"""
            INSERT INTO simulation.trainings (id, revision, request_key, name, normalized_name, seed, state, queue_position,
                trainer, created, started, ended, threshold_not_reached, failure_reason, failure_stage, failure_episodes,
                failure_time, failure_trace_id, failure_trainer_text, actor_speed, block_share_percent, exit_reward,
                largest_map, penalty, threshold_percent, vision_radius)
            VALUES
                (1, 1, NULL, 'Waiting', 'WAITING', 5, 1, 7, NULL, now(), NULL, NULL, false,
                    NULL, NULL, NULL, NULL, NULL, NULL, 3, 0, 2.5, 100, -1.25, 80, 3),
                (2, 9, NULL, 'Old', 'OLD', 6, 4, 2, '{TrainerJson}', now(), now(), now(), false,
                    2, 2, 7, now(), '0123456789abcdef0123456789abcdef', 'text', 3, 20, 1, 20, -1, 80, 3),
                (3, 4, NULL, 'Running', 'RUNNING', 7, 2, 3, '{TrainerJson}', now(), now(), NULL, false,
                    NULL, NULL, NULL, NULL, NULL, NULL, 3, 20, 1, 20, -1, 80, 3),
                (4, 8, '{OldKey}', 'Repeated', 'REPEATED', -8, 3, 4, '{TrainerJson}', now(), now(), now(), true,
                    NULL, NULL, NULL, NULL, NULL, NULL, 3, 20, 1, 20, -1, 80, 3);
            INSERT INTO simulation.training_stages (training_id, number, games, steps_per_game, state, episodes,
                latest_episodes, latest_won, latest_won_steps, running_time, wanted_episodes, max_turns, side)
            SELECT 1, n, 8, 2048, 1, 0, 0, 0, 0, '0', 100 + n, 100 + n, 10 * n FROM generate_series(1, 10) n;
            INSERT INTO simulation.training_stages (training_id, number, games, steps_per_game, state, episodes,
                latest_episodes, latest_won, latest_won_steps, running_time, wanted_episodes, max_turns, side)
            VALUES
                (2, 1, 8, 2048, 3, 150, 150, 140, 900, '61 s', 150, 200, 10), (2, 2, 4, 3600, 2, 7, 7, 1, 9, '3 s', 110, 400, 20),
                (3, 1, 8, 2048, 3, 160, 160, 150, 950, '62 s', 160, 200, 10), (3, 2, 4, 3600, 2, 8, 8, 2, 19, '4 s', 120, 400, 20),
                (4, 1, 8, 2048, 4, 170, 170, 1, 9, '63 s', 170, 200, 10), (4, 2, 4, 3600, 4, 130, 130, 1, 29, '5 s', 130, 400, 20);
            INSERT INTO simulation.trained_models (training_id, stage, input_version, onnx)
            VALUES (2, 1, 1, decode('{Convert.ToHexString(Model)}', 'hex'));
            SELECT setval(pg_get_serial_sequence('simulation.trainings', 'id'), 4);
            """);
        var trainings = await ReadAsync("trainings item ORDER BY id", "largest_map");
        var stages = await ReadAsync("training_stages item ORDER BY training_id, number", "side");
        var models = await ReadAsync("trained_models item", "");
        string[] presets = await ReadAsync("presets item", "");
        var sides = await QueryAsync(
            "SELECT concat_ws(' ', training_id, number, side, side) FROM simulation.training_stages ORDER BY training_id, number");
        Assert.AreEqual((4, 16, 1, 1), (trainings.Length, stages.Length, models.Length, presets.Length));

        var run = await MigrationRunner.RunAsync(database, Token);

        Assert.AreEqual((0, 5), (run.ExitCode, run.GetApplied("Simulation")), run.Output);
        Assert.AreSequenceEqual(trainings, await ReadAsync("trainings item ORDER BY id", NewTrainingColumns));
        Assert.AreSequenceEqual(stages, await ReadAsync("training_stages item ORDER BY training_id, number", "width,height,with_enemies,latest_caught"));
        Assert.AreSequenceEqual(models, await ReadAsync("trained_models item", "side"));
        Assert.AreSequenceEqual(
            presets,
            await ReadAsync(
                "presets item", "map_enemy_count,map_enemy_distance,enemy_speed,enemy_vision_radius,enemy_brain,enemy_model_id"));
        Assert.AreSequenceEqual(
            sides,
            await QueryAsync(
                "SELECT concat_ws(' ', training_id, number, width, height) FROM simulation.training_stages ORDER BY training_id, number"));

        // The database has no value of its own that could take the place of one of the program.
        Assert.AreSequenceEqual(
            ["height NO -", "width NO -"],
            await QueryAsync(
                """
                SELECT concat_ws(' ', column_name, is_nullable, coalesce(column_default, '-')) FROM information_schema.columns
                WHERE table_schema = 'simulation' AND (table_name, column_name) IN (('training_stages', 'width'),
                    ('training_stages', 'height'), ('training_stages', 'side'), ('trainings', 'largest_map')) ORDER BY 1
                """));

        var player = new Player(_ => true);
        await using var trainer = await ScriptedTrainer.StartAsync(player.PlayAsync);
        await using var scenario = SeriesScenario.StartWithoutWaiting(
            database, Token, new Dictionary<string, string?> { ["Trainer:Address"] = trainer.Address });
        await scenario.Host.WaitUntilReadyAsync(Token);

        // A repeated start of before the migration, with a body of today.
        var (status, text, _) = await scenario.PostAsync("/trainings", Create(thresholdPercent: 80, (10, 10)), OldKey);
        Assert.AreEqual((HttpStatusCode.OK, """{"id":4,"name":"Repeated","seed":-8}"""), (status, text));

        var waiting = await WaitForEndAsync(scenario, 1);
        Assert.AreEqual(("Completed", false, "Waiting", 5L), (waiting.State, waiting.ThresholdNotReached, waiting.Name, waiting.Seed));
        Assert.AreEqual((2.5m, -1.25m), (waiting.ExitReward, waiting.Penalty));
        Assert.AreSequenceEqual(
            Enumerable.Range(1, 10).Select(number => (number, 10 * number, 10 * number, 100 + number, 100 + number, "Reached")),
            waiting.Stages.Select(stage =>
                (stage.Number, stage.Width, stage.Height, stage.EpisodesToPlay, stage.MaxTurns, stage.State)));
        Assert.AreSequenceEqual(Enumerable.Range(1, 10).Select(number => (10 * number, 10 * number)), player.Sizes);

        var interrupted = await scenario.ReadAsync<TrainingDto>("/trainings/3");
        Assert.AreEqual(("Failed", "Interrupted", 2, 8L),
            (interrupted.State, interrupted.Failure!.Code, interrupted.Failure.Stage, interrupted.Failure.Episodes));
        Assert.AreEqual(4, (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Total);

        Assert.AreSequenceEqual(
            [new ModelDto(2, "Old", ActorSides.Hero, Radius, SeesEnemies: false, TrainingFailed: true)],
            (await scenario.ReadAsync<ModelDto[]>("/models")).Where(model => model.Id == 2));

        // Seed, side of the map and steps. Played by Host of commit f3b0ef3 with the training 2 of above, over its API.
        foreach (var line in SavedRows.ReadFixture("old-model-episodes.txt").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Trim().Split(' ', 3);
            var steps = await PlayWithOldModelAsync(scenario, long.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture));
            Assert.AreEqual(parts[2], steps, $"Seed {parts[0]}");
        }

        Task ExecuteAsync(string sql) => PostgresServer.ExecuteAsync(database, sql, Token);

        Task<string[]> QueryAsync(string sql) => PostgresServer.QueryAsync(database, sql, Token);

        Task<string[]> ReadAsync(string rows, string without) => QueryAsync(
            $"SELECT (to_jsonb(item) - '{{{without}}}'::text[])::text FROM simulation.{rows}");
    }

    /// <summary>Of the enemies (feature 0014).</summary>
    private const string NewTrainingColumns =
        "learns,learnings_per_phase,actor_brain,model_id,enemy_count,enemy_distance,enemy_speed,enemy_vision_radius,enemy_brain,enemy_model_id,"
        + "caught_penalty,enemy_catch_reward,enemy_catch_bonus,enemy_exit_penalty,enemy_penalty,hero_learnings,enemy_learnings,"
        + "hero_model_stage,enemy_model_stage,deleted_opponent_name";

    private const string TrainerJson =
        """{"Versions": {"torch": "2.16.0"}, "LearningParameters": {"gamma": "0.99"}}""";

    private async Task<string> PlayWithOldModelAsync(SeriesScenario scenario, long seed, int side)
    {
        scenario.Brain.Know(seed, 1);
        var (status, text, _) = await scenario.PostAsync("/live-runs", new StartLiveRunDto
        {
            Brain = "TrainedModel", ModelId = 2, Seed = seed, Width = side, Height = side, MaxTurns = 30,
        });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var path = $"/live-runs/{JsonElement.Parse(text).GetProperty("id").GetString()}";
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                var liveRun = await scenario.ReadAsync<LiveRunDto>(path);
                return (liveRun.State == "Completed", $"Last seen: {liveRun}");
            },
            Token);
        var steps = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps?take=100");
        Assert.HasCount(steps.Total, steps.Items);
        return string.Join(',', steps.Items.Select(step => $"{step.Action} {step.Result}"));
    }

    private static StartTrainingDto Create(int thresholdPercent, params (int Width, int Height)[] stages) => new()
    {
        BlockSharePercent = 0,
        VisionRadius = Radius,
        ThresholdPercent = thresholdPercent,
        Seed = 1,
        Stages =
        [
            .. stages.Select(size => new StartTrainingStageDto
            {
                Width = size.Width, Height = size.Height, Episodes = 100, MaxTurns = 100,
            }),
        ],
    };

    private Task<SeriesScenario> StartAsync(ScriptedTrainer trainer) => SeriesScenario.StartAsync(
        server, Token, new Dictionary<string, string?> { ["Trainer:Address"] = trainer.Address });

    private static async Task<(long Id, string Name)> StartTrainingAsync(SeriesScenario scenario, StartTrainingDto training)
    {
        var (status, text, _) = await scenario.PostAsync("/trainings", training);
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var started = JsonSerializer.Deserialize<TrainingStartedDto>(text, JsonSerializerOptions.Web)!;
        return (started.Id, started.Name);
    }

    private async Task<TrainingDto> WaitForEndAsync(SeriesScenario scenario, long id)
    {
        TrainingDto? training = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                return (training.Ended is not null, $"Last seen: {training}");
            },
            Token);
        return training!;
    }

    private static async Task AssertIsTheSameAfterARestartAsync(SeriesScenario scenario, long id)
    {
        var before = (await scenario.ReadAsync<JsonElement>($"/trainings/{id}")).GetRawText();
        await scenario.RestartAsync();
        Assert.AreEqual(before, (await scenario.ReadAsync<JsonElement>($"/trainings/{id}")).GetRawText());
    }

    /// <summary>
    /// The learner of a training on maps without blocks. In a stage where it finds the exit it goes to the lowest row, right to
    /// the last column and up, so it always finds it. In the others it stays.
    /// </summary>
    private sealed class Player(Func<int, bool> finds)
    {
        /// <summary>Of every game, in their order.</summary>
        private float[][] inputs = [];

        /// <summary>One for every stage that has begun, from the inputs.</summary>
        public List<(int Width, int Height)> Sizes { get; } = [];

        /// <summary>The ended episodes of every stage.</summary>
        public List<long> Episodes { get; } = [];

        public Task PlayAsync(ScriptedCall call) => call.PlayAsync(Model, (_, game) => Choose(game), message =>
        {
            Look(message);
            return Task.FromResult(false);
        });

        private void Look(HostMessage message)
        {
            if (message.StartStage is { } stage)
            {
                inputs = [.. stage.Deciders.Select(actor => actor.Input.ToArray())];
                Sizes.Add(GetSize(0));
                Episodes.Add(0);
            }
            else if (message.Step is { } step)
            {
                inputs = [.. step.Deciders.Select(actor => actor.Input.ToArray())];
                Episodes[^1] += step.Completed.Count(decision => decision.Ended);
            }

            // Every game of a stage has its size.
            for (var game = 0; game < inputs.Length; game++)
            {
                if (GetSize(game) != Sizes[^1])
                {
                    throw new InvalidOperationException($"{GetSize(game)} in stage {Sizes.Count}");
                }
            }
        }

        private (int Width, int Height) GetSize(int game) =>
            ((int)MathF.Round(GetNumber(game, 4) * 100), (int)MathF.Round(GetNumber(game, 3) * 100));

        private int Choose(int game)
        {
            if (!finds(Sizes.Count))
            {
                return Stay;
            }

            var (width, height) = Sizes[^1];
            var x = (int)MathF.Round(GetNumber(game, 6) * width);
            var y = (int)MathF.Round(GetNumber(game, 5) * height);
            return x == width - 1 ? Up : y > 0 ? DownRight : Right;
        }

        private float GetNumber(int game, int fromEnd) => inputs[game][^fromEnd];
    }
}
