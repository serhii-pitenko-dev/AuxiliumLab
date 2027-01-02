using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;
using Aisandbox.Training.V1;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Whole trainings with everything of Host real: the API, the database, the games, the gRPC client and the ONNX runtime. Only
/// the trainer is a <see cref="ScriptedTrainer"/>, which returns a file that the real one has made.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingOverGrpcTests
{
    private const string Brain = "TrainedModel";

    /// <summary>Of the model that the trainer returns.</summary>
    private const int Radius = 3;
    private const long Seed = 1234567;

    /// <summary>Of requirement 6, written a second time on purpose. A series with this seed plays the maps of the training.</summary>
    private const long SeedOfTheMaps = Seed ^ 0x547261696E696E67;

    private const int Speed = 3;
    private const int MaxTurns = 5;

    private static readonly byte[] Model = ReadModel(Radius);

    /// <summary>Never "stay", so an action is always one step. Every game does something else.</summary>
    private static readonly int[] Moves = [4, 7, 1, 4, 9, 4, 2, 6, 3, 1, 8, 7, 4];

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// The figures of the page are calculated here a second time, from the messages that the trainer got. The training is ended
    /// in its second stage by a restart of Host.
    /// </summary>
    [TestMethod]
    public async Task FiguresAreThoseOfTheMessagesAlsoAfterARestart()
    {
        var messages = new List<HostMessage>();
        var stages = 0;
        var isHeld = new TaskCompletionSource();
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, ChooseMove, async message =>
        {
            stages += message.StartStage is null ? 0 : 1;
            if (stages == 2)
            {
                isHeld.TrySetResult();
                await call.StaySilentAsync();
            }

            messages.Add(message);
            return false;
        }));
        await using var scenario = await StartAsync(trainer.Address);
        var id = (await StartTrainingAsync(scenario, Create(stages: 2))).Id;
        await isHeld.Task.WaitAsync(Token);

        var training = await GetTrainingAsync(scenario, id);
        Assert.AreEqual("Running", training.State);
        AssertFigures(messages, training.Stages[0]);
        Assert.AreEqual(("Running", 0L, null, null), Describe(training.Stages[1]));
        await AssertCannotBeChosenAsync(scenario, id);

        await scenario.RestartAsync();

        var after = await GetTrainingAsync(scenario, id);
        Assert.AreEqual(("Failed", "Interrupted", 2), (after.State, after.Failure!.Code, after.Failure.Stage));
        Assert.AreSequenceEqual(training.Stages.Select(Describe), after.Stages.Select(Describe));
        Assert.AreEqual(ScriptedCallEnd.Cancelled, await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token));
        Assert.AreEqual(
            new ModelDto(id, training.Name, ActorSides.Hero, Radius, SeesEnemies: false, TrainingFailed: true),
            (await scenario.ReadAsync<ModelDto[]>("/models")).Single());
        await PlayAsync(scenario, id, seed: 9);
    }

    /// <summary>The live run and the series play long after the trainer is off.</summary>
    [TestMethod]
    public async Task ModelPlaysTheSameEpisodesAgainAndAgainWithoutTheTrainer()
    {
        long id;
        var messages = new List<HostMessage>();
        SeriesScenario scenario;
        await using (var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, ChooseMove, message =>
        {
            messages.Add(message);
            return Task.FromResult(false);
        })))
        {
            scenario = await StartAsync(trainer.Address);
            id = (await StartTrainingAsync(scenario, Create(stages: 2) with { ThresholdPercent = 100 })).Id;
            var training = await WaitForEndAsync(scenario, id);
            Assert.AreEqual(("Completed", true), (training.State, training.ThresholdNotReached));

            // Spec 0021, AC-25: what commit 24bf1a2 has sent, before collisions were counted. AC-22: no enemies, so no share.
            Assert.AreEqual("c0639d0e6eb90e20b7e0a20bd88c73b3", MessagesHash.Calculate(messages));
            Assert.IsTrue(training.Stages.All(stage =>
                (stage.WalkedIntoEnemy, stage.EnemiesInEachOthersWay) == (new CountedShareDto(0, 0), new CountedShareDto(0, 0))));
            Assert.IsTrue(training.Stages.All(stage => stage.State == "NotReached"));
            Assert.AreEqual(ScriptedCallEnd.ClosedByHost, await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token));
        }

        await using (scenario)
        {
            Assert.AreEqual("Unhealthy", (await scenario.ReadAsync<JsonElement>("/health/trainer")).GetProperty("status").GetString());
            Assert.AreSequenceEqual(await PlayAsync(scenario, id, seed: 9), await PlayAsync(scenario, id, seed: 9));

            const int episodes = 30;
            var settings = new StartSeriesDto
            {
                Episodes = episodes,
                Seed = 12,
                Width = 12,
                MaxTurns = 40,
                Brain = Brain,
                ModelId = id,
                Recording = new RecordingSettingsDto(),
            };
            var all = new List<(SeriesDto Series, string[] Episodes)>();
            foreach (var threads in new[] { 1, 8, 1, 8 })
            {
                var series = await scenario.RunSeriesAsync(settings with { Threads = threads });
                Assert.AreEqual((Radius, id), (series.VisionRadius, series.ModelId));
                all.Add((series, await ReadEpisodesAsync(scenario, series.Id, episodes)));
            }

            Assert.IsGreaterThan(episodes / 2, all[0].Episodes.Distinct().Count());
            foreach (var (_, other) in all.Skip(1))
            {
                Assert.AreSequenceEqual(all[0].Episodes, other);
            }

            await AssertComparisonAsync(scenario, settings, all[0].Series);
        }
    }

    /// <summary>
    /// The first game of a training and a live run on its map with the same actions: the trainer and the model in Host get the
    /// same numbers.
    /// </summary>
    [TestMethod]
    public async Task ModelGetsTheSameInputInATrainingAndInALiveRun()
    {
        var inputs = new List<float[]>();
        var hasEnded = false;
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, ChooseMove, message =>
        {
            if ((message.StartStage?.Deciders ?? message.Step?.Deciders) is { } deciders && !hasEnded)
            {
                hasEnded = message.Step?.Completed.Any(decision => decision is { Game: 0, Ended: true }) is true;
                if (!hasEnded)
                {
                    inputs.Add([.. deciders.Single(actor => actor.Game == 0).Input]);
                }
            }

            return Task.FromResult(false);
        }));
        var model = new ScriptedModel(Radius, decision => (ActorAction)ChooseMove(decision, 0));
        await using var scenario = await StartAsync(
            trainer.Address, configure: services => services.AddSingleton<IModelEvaluatorFactory>(model));
        var id = (await StartTrainingAsync(scenario, Create(stages: 1) with { BlockSharePercent = 30 })).Id;
        await WaitForEndAsync(scenario, id);

        scenario.Brain.Know(SeedOfTheMaps, 1);
        var liveRun = Read<LiveRunStartedDto>(await scenario.PostAsync("/live-runs", new StartLiveRunDto
        {
            Seed = SeedOfTheMaps,
            Width = 10,
            Height = 10,
            BlockSharePercent = 30,
            MaxTurns = MaxTurns,
            Brain = Brain,
            ModelId = id,
        }));
        var played = await WaitForLiveRunAsync(scenario, liveRun.Id);

        Assert.IsTrue(hasEnded);
        Assert.IsGreaterThan(1, inputs.Count);
        Assert.AreEqual(inputs.Count, played.Steps);
        Assert.HasCount(inputs.Count, model.Inputs);
        for (var step = 0; step < inputs.Count; step++)
        {
            Assert.AreSequenceEqual(inputs[step], model.Inputs[step], $"Step {step}");
        }
    }

    /// <summary>
    /// Spec 0014, AC-11: as above for two enemies and version 2 of the input. Both follow the moves of one list, in the order of
    /// their decisions; GoRight plays the hero.
    /// </summary>
    [TestMethod]
    public async Task ModelOfTheEnemiesGetsTheSameInputInATrainingAndInALiveRun()
    {
        const int numbersPerCell = 7;
        var inputs = new List<float[]>();
        var hasEnded = false;
        var file = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(file, ChooseMove, message =>
        {
            if ((message.StartStage?.Deciders ?? message.Step?.Deciders) is { } deciders && !hasEnded)
            {
                hasEnded = message.Step?.Completed.Any(decision => decision is { Game: 0, Ended: true }) is true;
                if (!hasEnded)
                {
                    inputs.Add([.. deciders.Single(actor => actor.Game == 0).Input]);
                }
            }

            return Task.FromResult(false);
        }));
        var model = new ScriptedModel(Radius, decision => (ActorAction)ChooseMove(decision, 0), numbersPerCell);
        await using var scenario = await StartAsync(
            trainer.Address, configure: services => services.AddSingleton<IModelEvaluatorFactory>(model));
        scenario.Brain.Know(SeedOfTheMaps, 1000);
        var id = (await StartTrainingAsync(scenario, new StartTrainingDto
        {
            Name = "Hunters",
            Learns = "Enemies",
            Seed = Seed,
            BlockSharePercent = 10,
            Enemies = new EnemySettingsDto { Count = 2, Distance = 3, VisionRadius = Radius },
            Stages = [new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = MaxTurns }],
        })).Id;
        await WaitForEndAsync(scenario, id);

        var liveRun = Read<LiveRunStartedDto>(await scenario.PostAsync("/live-runs", new StartLiveRunDto
        {
            Seed = SeedOfTheMaps,
            Width = 10,
            Height = 10,
            BlockSharePercent = 10,
            MaxTurns = MaxTurns,
            Brain = "GoRight",
            Enemies = new EnemySettingsDto { Count = 2, Distance = 3, Brain = Brain, ModelId = id },
        }));
        var played = await WaitForLiveRunAsync(scenario, liveRun.Id);

        Assert.IsTrue(hasEnded);
        Assert.AreEqual(played.AllSteps - played.Steps, inputs.Count);
        Assert.AreEqual((numbersPerCell * 49) + 6, inputs[0].Length);
        Assert.IsTrue(inputs.Any(input => input.AsSpan(5 * 49, 49).ContainsAnyExcept(0f)), "The hero is never seen.");
        Assert.HasCount(inputs.Count, model.Inputs);
        for (var step = 0; step < inputs.Count; step++)
        {
            Assert.AreSequenceEqual(inputs[step], model.Inputs[step], $"Step {step}");
        }
    }

    [TestMethod]
    [DataRow("text")]
    [DataRow("broken")]
    [DataRow("silent")]
    [DataRow("model")]
    public async Task FailureInTheSecondStageKeepsTheModelOfTheFirst(string fault)
    {
        var trainings = 0;
        var isSilent = new TaskCompletionSource();
        await using var trainer = await ScriptedTrainer.StartAsync(call =>
        {
            var isFirst = ++trainings == 1;
            var stage = 0;
            var message = 0;
            return call.PlayAsync(Model, ChooseMove, async sent =>
            {
                (stage, message) = sent.StartStage is null ? (stage, message + 1) : (stage + 1, 0);
                if (!isFirst || stage != 2 || (fault == "model" ? sent.Step is not { FinishStage: true } : message != 20))
                {
                    return false;
                }

                switch (fault)
                {
                    case "text":
                        await call.SendFailureAsync(new string('a', 6000) + new string('b', 4000));
                        break;
                    case "broken":
                        await call.BreakConnectionAsync();
                        break;
                    case "silent":
                        isSilent.SetResult();
                        await call.StaySilentAsync();
                        break;
                    default:
                        await call.SendModelAsync(ReadModel(5));
                        Assert.IsNull(await call.ReadAsync(), "Host closes its side.");
                        break;
                }

                return true;
            });
        });
        var clock = new RetryClock();
        await using var scenario = await StartAsync(trainer.Address, clock);
        var id = (await StartTrainingAsync(scenario, Create(stages: 2))).Id;
        var next = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
        if (fault == "silent")
        {
            await isSilent.Task.WaitAsync(Token);
            clock.Advance(TimeSpan.FromSeconds(119));
            Assert.AreEqual("Running", (await GetTrainingAsync(scenario, id)).State);
            clock.Advance(TimeSpan.FromSeconds(1));
        }

        var training = await WaitForEndAsync(scenario, id);
        Assert.AreEqual(("Failed", true), (training.State, training.HasUsableModel));
        var failure = training.Failure!;
        Assert.AreEqual(("TrainerFailed", 2, training.Stages[1].Episodes), (failure.Code, failure.Stage, failure.Episodes));
        Assert.AreEqual(fault == "model", failure.Episodes > 0, "Saved before the learning.");
        Assert.AreEqual(fault == "text" ? new string('b', 4000) : null, failure.TrainerText);
        Assert.HasCount(32, failure.TraceId!);
        Assert.AreEqual(("NotReached", "Running"), (training.Stages[0].State, training.Stages[1].State));
        Assert.IsGreaterThan(1000, training.Stages[0].Episodes);
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, next)).State);
        Assert.AreSequenceEqual(
            [
                new ModelDto(next, $"PPO 10x10 b20 r3 s3 #{next}", ActorSides.Hero, Radius, SeesEnemies: false, TrainingFailed: false),
                new ModelDto(id, $"PPO 20x20 b20 r3 s3 #{id}", ActorSides.Hero, Radius, SeesEnemies: false, TrainingFailed: true),
            ],
            await scenario.ReadAsync<ModelDto[]>("/models"));
        await PlayAsync(scenario, id, seed: 9);
    }

    /// <summary>
    /// Spec 0014, AC-14, AC-17 and requirement 19: both models of every stage are saved together, or none of them, also when an
    /// action of one of the actors is missing. The marks of the stages are read again by another Host.
    /// </summary>
    [TestMethod]
    [DataRow("BothInTurns", 7, null)]
    [DataRow("BothInTurns", 7, "missing")]
    [DataRow("BothInTurns", 7, "twice")]
    [DataRow("BothInTurns", 7, "damaged")]
    [DataRow("BothInTurns", 7, "action")]
    [DataRow("BothAtOnce", null, null)]
    [DataRow("BothAtOnce", null, "missing")]
    [DataRow("BothAtOnce", null, "twice")]
    [DataRow("BothAtOnce", null, "damaged")]
    [DataRow("BothAtOnce", null, "action")]
    public async Task ModelsOfBothSidesAreThoseOfOneStage(string mode, int? learningsPerPhase, string? fault)
    {
        var file = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));
        var starts = new List<StartTraining>();
        var stage = 0;
        HostMessage? sentAfterTheFault = null;
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(file, ChooseMove, async message =>
        {
            stage += message.StartStage is null ? 0 : 1;
            if (message.StartTraining is { } start)
            {
                starts.Add(start);
            }

            if (fault is null || stage != 2 || message.Step is not { } step)
            {
                return false;
            }

            if (fault == "action")
            {
                await call.SendActionsAsync([.. step.Deciders.Skip(1).Select(_ => 1)]);
                sentAfterTheFault = await call.ReadAsync();
                return true;
            }

            if (!step.FinishStage)
            {
                return false;
            }

            Side[] sides = fault switch
            {
                "missing" => [Side.Hero],
                "twice" => [Side.Enemy, Side.Enemy],
                _ => [Side.Hero, Side.Enemy],
            };
            await call.SendAsync(new TrainerMessage
            {
                StageModels = new StageModels
                {
                    Models =
                    {
                        sides.Select(side => new SideModel
                        {
                            Side = side,
                            Onnx = Google.Protobuf.ByteString.CopyFrom(
                                fault == "damaged" && side == Side.Enemy ? new byte[] { 1, 2, 3 } : file),
                        }),
                    },
                    Learnings =
                    {
                        new[] { Side.Hero, Side.Enemy }.Select(
                            side => new Learnings { Side = side, Count = 2, Learned = new Learned { Decisions = 256 } }),
                    },
                },
            });
            sentAfterTheFault = await call.ReadAsync();
            return true;
        }));
        await using var scenario = await StartAsync(trainer.Address);
        var id = (await StartTrainingAsync(scenario, new StartTrainingDto
        {
            Name = "Both",
            Learns = mode,
            LearningsPerPhase = learningsPerPhase,
            Seed = Seed,
            VisionRadius = Radius,
            Enemies = new EnemySettingsDto { Count = 2, Distance = 3, VisionRadius = Radius },
            Stages =
            [
                .. Enumerable.Repeat(
                    new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = MaxTurns }, 2),
            ],
        })).Id;
        await WaitForEndAsync(scenario, id);
        await scenario.RestartAsync();
        Assert.IsNull(sentAfterTheFault, "Host has nothing more to say, so nothing of that message was played.");

        var training = await GetTrainingAsync(scenario, id);
        var savedStage = fault is null ? 2 : 1;
        Assert.AreEqual(
            (fault is null ? "Completed" : "Failed", mode, learningsPerPhase, null),
            (training.State, training.Learns, training.LearningsPerPhase, training.ThresholdPercent));
        Assert.AreEqual(fault is null ? null : "TrainerFailed", training.Failure?.Code);
        Assert.AreSequenceEqual(
            ["Finished", fault is null ? "Finished" : "Running"], training.Stages.Select(item => item.State));
        Assert.AreSequenceEqual(
            [
                new TrainingSideDto(ActorSides.Hero, savedStage, HasUsableModel: true, SeesEnemies: true),
                new TrainingSideDto(ActorSides.Enemy, savedStage, HasUsableModel: true, SeesEnemies: true),
            ],
            training.Sides);
        Assert.AreSequenceEqual(
            [$"1 {savedStage}", $"2 {savedStage}"],
            await scenario.QueryAsync("SELECT concat_ws(' ', side, stage) FROM simulation.trained_models ORDER BY side"));
        Assert.HasCount(2, await scenario.ReadAsync<ModelDto[]>("/models"));
        var sent = starts.Single();
        Assert.AreEqual((learningsPerPhase ?? 0, 2), (sent.LearningsPerPhase, sent.InputVersion));
        Assert.AreSequenceEqual([Side.Hero, Side.Enemy], sent.Sides.Select(item => item.Side));
    }

    /// <summary>
    /// The messages of a training are small, so the script answers in advance and does not read: the window of the call is
    /// full in the middle of a message, and Host is certainly writing when the connection breaks.
    /// </summary>
    [TestMethod]
    public async Task ConnectionThatBreaksWhileHostWritesIsAFailureOfTheTrainer()
    {
        const int answers = 500;
        var trainings = 0;
        var isFull = false;
        await using var trainer = await ScriptedTrainer.StartAsync(async call =>
        {
            if (++trainings > 1)
            {
                await call.PlayAsync(Model, ChooseMove);
                return;
            }

            await call.SendStartedAsync();
            for (var decision = 0; decision < answers; decision++)
            {
                await call.SendActionsAsync([.. Enumerable.Range(0, 8).Select(game => ChooseMove(decision, game))]);
            }

            await call.WaitForFullWindowAsync();
            isFull = true;
            await call.BreakConnectionAsync();
        });
        await using var scenario = await StartAsync(trainer.Address);
        var id = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
        var next = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;

        var training = await WaitForEndAsync(scenario, id);

        Assert.IsTrue(isFull);
        Assert.AreEqual(("Failed", false), (training.State, training.HasUsableModel));
        var failure = training.Failure!;
        Assert.AreEqual(("TrainerFailed", 1, 0L, null), (failure.Code, failure.Stage, failure.Episodes, failure.TrainerText));
        Assert.HasCount(32, failure.TraceId!);
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, next)).State);
    }

    /// <summary>
    /// The trainer goes off in the first stage of the first training. The second one waits a minute for it, the third one finds
    /// it back at its address.
    /// </summary>
    [TestMethod]
    public async Task TrainingWithoutATrainerHasNoModel()
    {
        var isHeld = new TaskCompletionSource();
        var clock = new RetryClock();
        var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, ChooseMove, async message =>
        {
            if (message.Step is not null)
            {
                isHeld.TrySetResult();
                await call.StaySilentAsync();
            }

            return false;
        }));
        try
        {
            await using var scenario = await StartAsync(trainer.Address, clock);
            var first = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
            var second = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
            var third = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
            await isHeld.Task.WaitAsync(Token);
            var port = trainer.Port;
            await trainer.DisposeAsync();

            var failed = await WaitForEndAsync(scenario, first);
            Assert.AreEqual(
                ("Failed", "TrainerFailed", 1, 0L),
                (failed.State, failed.Failure!.Code, failed.Failure.Stage, failed.Failure.Episodes));
            Assert.AreEqual("Running", (await WaitForTrainingAsync(scenario, second, item => item.State != "Queued")).State);
            failed = await WaitForTrainingAsync(scenario, second, item => item.State != "Running", clock);
            Assert.AreEqual(("Failed", "TrainerNotAvailable", null), (failed.State, failed.Failure!.Code, failed.Failure.Stage));
            foreach (var id in new[] { first, second })
            {
                Assert.IsFalse((await GetTrainingAsync(scenario, id)).HasUsableModel);
                await AssertCannotBeChosenAsync(scenario, id);
            }

            trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, ChooseMove), port);
            Assert.AreEqual("Completed", (await WaitForTrainingAsync(scenario, third, item => item.Ended is not null, clock)).State);
            Assert.AreEqual(third, (await scenario.ReadAsync<ModelDto[]>("/models")).Single().Id);
        }
        finally
        {
            await trainer.DisposeAsync();
        }
    }

    /// <summary>The first one is cancelled while the trainer learns, the others while they wait and after their ends.</summary>
    [TestMethod]
    public async Task CancelledTrainingLeavesNothingAndTheNextOneRuns()
    {
        var trainings = 0;
        var isLearning = new TaskCompletionSource();
        await using var trainer = await ScriptedTrainer.StartAsync(call =>
        {
            var number = ++trainings;
            return call.PlayAsync(Model, ChooseMove, async message =>
            {
                if (message.Step is not { FinishStage: true } || number == 2)
                {
                    return false;
                }

                if (number == 1)
                {
                    isLearning.SetResult();
                    await call.StaySilentAsync();
                }

                await call.SendFailureAsync("planned");
                return true;
            });
        });
        await using var scenario = await StartAsync(trainer.Address);
        var running = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
        var waiting = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
        var completed = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
        var failed = (await StartTrainingAsync(scenario, Create(stages: 1))).Id;
        await isLearning.Task.WaitAsync(Token);
        Assert.AreEqual("Running", (await GetTrainingAsync(scenario, running)).State);
        Assert.AreEqual("Queued", (await GetTrainingAsync(scenario, waiting)).State);

        await CancelAsync(scenario, waiting);
        await CancelAsync(scenario, running);

        Assert.AreEqual(ScriptedCallEnd.Cancelled, await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token));
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, completed)).State);
        Assert.AreEqual("Failed", (await WaitForEndAsync(scenario, failed)).State);
        await CancelAsync(scenario, completed);
        await CancelAsync(scenario, failed);
        Assert.AreSequenceEqual(
            ["0 0 0"],
            await scenario.QueryAsync("SELECT concat_ws(' ', (SELECT count(*) FROM simulation.trainings), "
                + "(SELECT count(*) FROM simulation.training_stages), (SELECT count(*) FROM simulation.trained_models))"));
    }

    [TestMethod]
    public async Task RequestKeyFindsItsTrainingWhateverTheTrainerDoes()
    {
        var isHeld = new TaskCompletionSource();
        var trainer = await ScriptedTrainer.StartAsync(async call =>
        {
            isHeld.TrySetResult();
            await call.StaySilentAsync();
        });
        try
        {
            await using var scenario = await StartAsync(trainer.Address);
            var command = Create(stages: 1) with { Name = "Mine" };
            var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => scenario.PostAsync("/trainings", command, "key")));
            var started = Read<TrainingStartedDto>(answers.Single(answer => answer.Status == HttpStatusCode.Created));
            Assert.AreEqual(new TrainingStartedDto(1, "Mine", Seed), started);
            Assert.AreEqual(4, answers.Count(answer => answer.Status == HttpStatusCode.OK));
            Assert.HasCount(1, answers.Select(answer => answer.Text).Distinct());

            await isHeld.Task.WaitAsync(Token);
            Assert.IsTrue(trainer.IsBusy);
            var other = Create(stages: 1);
            Assert.AreEqual(HttpStatusCode.Created, (await scenario.PostAsync("/trainings", other)).Status, "A busy trainer is enough.");

            using (await scenario.Host.Client.PutAsJsonAsync("/api/trainings/1/name", new RenameTrainingDto { Name = "Yours" }, Token))
            {
            }

            await trainer.DisposeAsync();
            var repeated = await scenario.PostAsync("/trainings", command, "key");
            Assert.AreEqual(HttpStatusCode.OK, repeated.Status);
            Assert.AreEqual(
                new TrainingStartedDto(1, "Yours", Seed),
                JsonSerializer.Deserialize<TrainingStartedDto>(repeated.Text, JsonSerializerOptions.Web));
            var refused = await scenario.PostAsync("/trainings", other, "other-key");
            Assert.AreEqual((HttpStatusCode.ServiceUnavailable, "TrainerNotAvailable"), (refused.Status, refused.Code));
            Assert.AreEqual(2, (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Total);

            trainer = await ScriptedTrainer.StartAsync(call => call.StaySilentAsync(), trainer.Port);
            await CancelAsync(scenario, 1);
            Assert.AreEqual(3, Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", command, "key")).Id);
        }
        finally
        {
            await trainer.DisposeAsync();
        }
    }

    /// <summary>
    /// Spec 0022, AC-14 and AC-9: every variant gives the trainer what its own ordinary training gives it, and two variants that
    /// differ only in the price of a hit differ only by the hits. So they have the same maps, also in the second stage, which
    /// begins after episodes were dropped at the end of the first one.
    /// </summary>
    [TestMethod]
    public async Task VariantsGiveTheTrainerWhatTheirOrdinaryTrainingsGiveIt()
    {
        var common = Create(stages: 2) with { ThresholdPercent = 1 };
        var (messages, trainings, points) = await TrainVariantsAsync(
            Model, common, "WallPenalty", [0, -0.005m], price => common with { WallPenalty = price });

        // Both stages have rollouts that end in the middle of episodes.
        var starts = messages[0].Count(message => message.StartStage is not null);
        Assert.AreEqual(2, starts);
        Assert.AreSequenceEqual(messages[0].Select(WithoutRewards), messages[1].Select(WithoutRewards));
        var stage = 0;
        var (hits, ofEpisode) = (new long[2], new long[8]);
        foreach (var (without, with) in messages[0].Zip(messages[1]))
        {
            if (without.StartStage is not null)
            {
                stage++;
                Assert.IsTrue(stage == 1 || ofEpisode.Any(count => count > 0), "No hit was in an episode that was dropped.");
                Array.Clear(ofEpisode);
                continue;
            }

            foreach (var (one, other) in (without.Step?.Completed ?? []).Zip(with.Step?.Completed ?? []))
            {
                var difference = other.Reward - one.Reward;
                Assert.IsTrue(difference == 0 || Math.Abs(difference + 0.005) < 1e-6, $"{difference}");
                ofEpisode[one.Game] += difference == 0 ? 0 : 1;
                if (one.Ended)
                {
                    hits[stage - 1] += ofEpisode[one.Game];
                    ofEpisode[one.Game] = 0;
                }
            }
        }

        // What the program has counted for its charts, for both variants.
        foreach (var ofTraining in points.Take(2))
        {
            Assert.AreSequenceEqual(
                hits,
                ofTraining.GroupBy(point => point.Stage).Select(group => group.Sum(point => point.Collisions!.BlockedSteps)));
        }

        Assert.IsTrue(hits.All(count => count > 1000), string.Join(", ", hits));
        Assert.AreSequenceEqual([0m, -0.005m, 0m, -0.005m], trainings.Select(training => training.WallPenalty!.Value));
    }

    /// <summary>AC-14: the same with a varying number of enemies. The maps are in the inputs.</summary>
    [TestMethod]
    public async Task VariantsWithMoreEnemiesHaveTheMapsOfTheirOrdinaryTrainings()
    {
        var enemies = new EnemySettingsDto { Count = 1, Distance = 2, Speed = 1, VisionRadius = 3, Brain = "Chaser" };
        var common = Create(stages: 2) with { ThresholdPercent = 1, Enemies = enemies };

        var (messages, trainings, _) = await TrainVariantsAsync(
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx")),
            common with { Enemies = enemies with { Count = null } },
            "EnemyValue",
            [1, 4],
            count => common with { Enemies = enemies with { Count = (int)count } });

        Assert.AreSequenceEqual([1, 4, 1, 4], trainings.Select(training => training.Stages[1].EnemyCount));
        Assert.AreNotEqual(MessagesHash.Calculate(messages[0]), MessagesHash.Calculate(messages[1]));
    }

    /// <summary>
    /// An experiment of two variants, and then each of them as an ordinary training, all with the same actions. Checks that the
    /// messages of both kinds are equal.
    /// </summary>
    /// <returns>Of variant 1, variant 2 and the two ordinary trainings: the messages, the results and the points.</returns>
    private async Task<(List<HostMessage>[] Messages, TrainingDto[] Trainings, TrainingPointDto[][] Points)> TrainVariantsAsync(
        byte[] model, StartTrainingDto common, string setting, decimal?[] values, Func<decimal, StartTrainingDto> create)
    {
        var messages = new List<List<HostMessage>>();
        await using var trainer = await ScriptedTrainer.StartAsync(call =>
        {
            var ofCall = new List<HostMessage>();
            messages.Add(ofCall);
            return call.PlayAsync(model, ChooseMove, message =>
            {
                ofCall.Add(message);
                return Task.FromResult(false);
            });
        });
        await using var scenario = await StartAsync(trainer.Address);
        scenario.Brain.Know(SeedOfTheMaps, 40_000);

        var experiment = Read<ExperimentStartedDto>(await scenario.PostAsync("/experiments", new StartExperimentDto
        {
            Variants = 2, Training = common, Settings = [new VaryingSettingDto { Setting = setting, Numbers = values }],
        }));
        Assert.AreEqual(Seed, experiment.Seed);
        List<long> ids =
        [
            .. (await scenario.ReadAsync<ExperimentDto>($"/experiments/{experiment.Id}")).Variants.Select(variant => variant.Training.Id),
        ];
        foreach (var value in values)
        {
            ids.Add((await StartTrainingAsync(scenario, create(value!.Value))).Id);
        }

        var trainings = new List<TrainingDto>();
        var points = new List<TrainingPointDto[]>();
        foreach (var id in ids)
        {
            trainings.Add(await WaitForEndAsync(scenario, id));
            points.Add(await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{id}/points?after=0"));
        }

        Assert.IsTrue(trainings.All(training => training.State == "Completed"), string.Join(Environment.NewLine, trainings));
        Assert.HasCount(4, messages);
        foreach (var variant in new[] { 0, 1 })
        {
            Assert.IsGreaterThan(300, messages[variant].Count);
            Assert.AreEqual(MessagesHash.Calculate(messages[variant + 2]), MessagesHash.Calculate(messages[variant]), $"Variant {variant + 1}");
        }

        return ([.. messages], [.. trainings], [.. points]);
    }

    private static HostMessage WithoutRewards(HostMessage message)
    {
        var copy = message.Clone();
        foreach (var completed in copy.Step?.Completed ?? [])
        {
            completed.Reward = 0;
        }

        return copy;
    }

    private static int ChooseMove(int decision, int game) => Moves[((decision * (game + 1)) + (decision / 7) + game) % Moves.Length];

    private static byte[] ReadModel(int radius) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", $"model-r{radius}.onnx"));

    /// <summary>
    /// 15 steps at most in an episode, so one rollout of 8 games with 2,048 steps has more than 1,000 episodes.
    /// </summary>
    private static StartTrainingDto Create(int stages) => new()
    {
        ActorSpeed = Speed,
        VisionRadius = Radius,
        Seed = Seed,
        Stages =
        [
            .. Enumerable.Range(1, stages).Select(
                number => new StartTrainingStageDto { Width = 10 * number, Height = 10 * number, Episodes = 100, MaxTurns = MaxTurns }),
        ],
    };

    private Task<SeriesScenario> StartAsync(
        string trainer, TimeProvider? clock = null, Action<IServiceCollection>? configure = null) => SeriesScenario.StartAsync(
        server, Token, new Dictionary<string, string?> { ["Trainer:Address"] = trainer }, clock, configure: configure);

    private static async Task<TrainingStartedDto> StartTrainingAsync(SeriesScenario scenario, StartTrainingDto training) =>
        Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", training));

    private static Task<TrainingDto> GetTrainingAsync(SeriesScenario scenario, long id) =>
        scenario.ReadAsync<TrainingDto>($"/trainings/{id}");

    private Task<TrainingDto> WaitForEndAsync(SeriesScenario scenario, long id) =>
        WaitForTrainingAsync(scenario, id, training => training.Ended is not null);

    /// <param name="clock">Goes on by a second with every look, so that Host tries again to reach the trainer.</param>
    private async Task<TrainingDto> WaitForTrainingAsync(
        SeriesScenario scenario, long id, Func<TrainingDto, bool> condition, RetryClock? clock = null)
    {
        TrainingDto? training = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                clock?.Advance(TimeSpan.FromSeconds(1));
                training = await GetTrainingAsync(scenario, id);
                return (condition(training), $"Last seen: {training}");
            },
            Token);
        return training!;
    }

    private async Task CancelAsync(SeriesScenario scenario, long id)
    {
        using var cancelled = await scenario.Host.Client.DeleteAsync($"/api/trainings/{id}", Token);
        Assert.AreEqual(HttpStatusCode.NoContent, cancelled.StatusCode);
        using var found = await scenario.Host.Client.GetAsync($"/api/trainings/{id}", Token);
        Assert.AreEqual(HttpStatusCode.NotFound, found.StatusCode);
    }

    private static async Task AssertCannotBeChosenAsync(SeriesScenario scenario, long id)
    {
        Assert.IsFalse((await scenario.ReadAsync<ModelDto[]>("/models")).Any(model => model.Id == id));
        foreach (var (path, body) in new (string, object)[]
        {
            ("/live-runs", new StartLiveRunDto { Brain = Brain, ModelId = id }),
            ("/series", new StartSeriesDto { Episodes = 1, Brain = Brain, ModelId = id }),
            ("/presets", new SavePresetDto { Name = "x", Brain = Brain, ModelId = id }),
        })
        {
            var (status, text, _) = await scenario.PostAsync(path, body);
            Assert.AreEqual(HttpStatusCode.BadRequest, status, path);
            Assert.IsTrue(JsonElement.Parse(text).GetProperty("errors").TryGetProperty("modelId", out _), text);
        }
    }

    private static (string State, long Episodes, double? FoundExits, double? WonSteps) Describe(TrainingStageDto stage) =>
        (stage.State, stage.Episodes, stage.FoundExitRate, stage.AverageWonSteps);

    /// <param name="messages">Of one stage with one rollout.</param>
    private static void AssertFigures(IReadOnlyList<HostMessage> messages, TrainingStageDto stage)
    {
        var steps = new int[8];
        var episodes = new List<(bool IsWon, int Steps)>();
        foreach (var step in messages.Where(message => message.Step is not null).Select(message => message.Step))
        {
            Assert.AreSequenceEqual(Enumerable.Range(0, steps.Length), step.Completed.Select(decision => decision.Game));
            foreach (var decision in step.Completed)
            {
                steps[decision.Game]++;
                if (decision.Ended)
                {
                    episodes.Add((decision.Reward > 0, steps[decision.Game]));
                    steps[decision.Game] = 0;
                }
            }
        }

        int[] won = [.. episodes.TakeLast(1000).Where(episode => episode.IsWon).Select(episode => episode.Steps)];
        Assert.IsGreaterThan(1000, episodes.Count);
        Assert.IsNotEmpty(won);
        Assert.AreNotEqual(won.Length / 1000.0, episodes.Count(episode => episode.IsWon) / (double)episodes.Count, 1e-9);
        Assert.AreEqual((long)episodes.Count, stage.Episodes);
        Assert.AreEqual(won.Length / 1000.0, stage.FoundExitRate!.Value, 1e-9);
        Assert.AreEqual(won.Average(), stage.AverageWonSteps!.Value, 1e-9);
        Assert.AreEqual("NotReached", stage.State);
    }

    /// <summary>The figures, the comparison and a Random series.</summary>
    private static async Task AssertComparisonAsync(SeriesScenario scenario, StartSeriesDto settings, SeriesDto withModel)
    {
        var random = await scenario.RunSeriesAsync(settings with { Brain = "Random", ModelId = null, VisionRadius = Radius });
        var otherRadius = await scenario.RunSeriesAsync(settings with { Brain = "Random", ModelId = null, VisionRadius = Radius + 1 });

        var same = await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={withModel.Id}&seriesId={random.Id}");
        Assert.IsTrue(same.SameConditions);
        var figures = same.Series.Single(item => item.Series.Id == withModel.Id);
        Assert.AreEqual((Brain, withModel.ModelName), (figures.Series.Brain, figures.Series.ModelName));
        Assert.AreEqual((double)withModel.Won / (withModel.Won + withModel.Lost), figures.SuccessRate!.Value, 1e-9);
        Assert.IsFalse((await scenario.ReadAsync<SeriesComparisonDto>(
            $"/statistics?seriesId={withModel.Id}&seriesId={otherRadius.Id}")).SameConditions);
    }

    private static async Task<string[]> ReadEpisodesAsync(SeriesScenario scenario, long series, int count)
    {
        var episodes = new string[count];
        for (var number = 1; number <= count; number++)
        {
            episodes[number - 1] =
                (await scenario.ReadAsync<JsonElement>($"/series/{series}/recordings/{number}")).GetProperty("body").GetRawText();
        }

        return episodes;
    }

    /// <summary>A live run with the model to its end. Returns its steps.</summary>
    private async Task<string[]> PlayAsync(SeriesScenario scenario, long model, long seed)
    {
        scenario.Brain.Know(seed, 1);
        var started = Read<LiveRunStartedDto>(await scenario.PostAsync(
            "/live-runs", new StartLiveRunDto { Brain = Brain, ModelId = model, Seed = seed, MaxTurns = 30 }));
        var ended = await WaitForLiveRunAsync(scenario, started.Id);
        Assert.IsNull(ended.Failure);
        Assert.AreEqual(Radius, ended.VisionRadius);
        var steps = (await scenario.ReadAsync<JsonElement>($"/live-runs/{started.Id}/steps?take=100")).GetProperty("items");
        Assert.IsGreaterThan(0, steps.GetArrayLength());
        return [.. steps.EnumerateArray().Select(step => step.GetRawText())];
    }

    private async Task<LiveRunDto> WaitForLiveRunAsync(SeriesScenario scenario, Guid id)
    {
        LiveRunDto? liveRun = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                liveRun = await scenario.ReadAsync<LiveRunDto>($"/live-runs/{id}");
                return (liveRun.State != "Running", $"Last seen: {liveRun}");
            },
            Token);
        return liveRun!;
    }

    private static T Read<T>((HttpStatusCode Status, string Text, string? Code) answer)
    {
        Assert.AreEqual(HttpStatusCode.Created, answer.Status, answer.Text);
        return JsonSerializer.Deserialize<T>(answer.Text, JsonSerializerOptions.Web)!;
    }
}
