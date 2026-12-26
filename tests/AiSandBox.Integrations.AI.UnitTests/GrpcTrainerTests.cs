using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Aisandbox.Training.V1;
using AiSandBox.Integrations.AI.Training;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Google.Protobuf;
using Microsoft.Extensions.Logging.Abstractions;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>The client of the trainer with the scripted trainer, over real HTTP/2.</summary>
[TestClass]
public sealed class GrpcTrainerTests
{
    private static readonly TimeSpan AlmostSilent = TimeSpan.FromSeconds(119);
    private static readonly byte[] Model = [1, 2, 3];
    private static readonly TrainerStart Start = new(Seed: -7, InputVersion: 1,
    [
        new Simulation.Contracts.LearningSide(ActorSide.Hero, InputSize: 2),
    ]);
    private static readonly TrainerStage TwoGames = new(Games: 2, RolloutDecisions: 6, MinLastDecisions: 4);
    private static readonly DecidingActor[] FirstDeciders = [Hero(0, 0, 1), Hero(1, 0.5f, 0.25f)];
    private static readonly TrainerStep Step = new(
        [new(0, new(1), 0.5f, Ended: false), new(1, new(1), -1, Ended: true)], [Hero(0, 1, 2), Hero(1, 3, 4)]);

    private static readonly TrainerMessage StartedAnswer = new() { Started = new Started() };

    private readonly WatchedClock clock = new();

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task TrainingGoesThroughOneCallThatHostCloses()
    {
        var received = new List<HostMessage>();
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(
            Model,
            (number, game) => 1 + number + game,
            message =>
            {
                received.Add(message);
                return Task.FromResult(false);
            }));
        using var client = Connect(trainer.Address);

        await using (var session = await client.OpenAsync(Start, Token))
        {
            Assert.AreEqual("256", session.Start.LearningParameters["batch_size"]);
            Assert.AreEqual("3.13", session.Start.Versions["python"]);
            for (var stage = 0; stage < 2; stage++)
            {
                Assert.AreSequenceEqual(
                    [ActorAction.Up, ActorAction.Down], (await session.StartStageAsync(TwoGames, FirstDeciders, Token)).Actions);
                Assert.AreSequenceEqual([ActorAction.Down, ActorAction.Left], (await session.StepAsync(Step, Token)).Actions);
                var models = await session.FinishStageAsync(Step, Token);
                Assert.AreSequenceEqual([ActorSide.Hero], models.Onnx.Keys);
                Assert.AreSequenceEqual(Model, models.Onnx[ActorSide.Hero]);
            }
        }

        var end = await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token);
        Assert.AreEqual(ScriptedCallEnd.ClosedByHost, end);
        var step = new Step
        {
            Completed =
            {
                new Completed { Game = 0, Actor = 1, Reward = 0.5f },
                new Completed { Game = 1, Actor = 1, Reward = -1, Ended = true },
            },
            Deciders = { ToMessage(0, 1, 2), ToMessage(1, 3, 4) },
        };
        var lastStep = step.Clone();
        lastStep.FinishStage = true;
        HostMessage[] stageMessages =
        [
            new()
            {
                StartStage = new StartStage
                {
                    Games = 2,
                    RolloutDecisions = 6,
                    MinLastDecisions = 4,
                    Deciders = { ToMessage(0, 0, 1), ToMessage(1, 0.5f, 0.25f) },
                },
            },
            new() { Step = step },
            new() { Step = lastStep },
        ];
        Assert.AreSequenceEqual(
            [
                new()
                {
                    StartTraining = new StartTraining
                    {
                        Seed = -7,
                        InputVersion = 1,
                        Sides = { new Aisandbox.Training.V1.LearningSide { Side = Side.Hero, InputSize = 2 } },
                    },
                },
                .. stageMessages,
                .. stageMessages,
            ],
            received);

        static Decider ToMessage(int game, params float[] input) =>
            new() { Game = game, Actor = 1, Side = Side.Hero, Input = { input } };
    }

    /// <summary>Two sides with unequal inputs, several actors of one game, a step without deciders.</summary>
    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task EverySideHasItsOwnInputLearningsAndModel()
    {
        var received = new List<HostMessage>();
        await using var trainer = await ScriptedTrainer.StartAsync(async call =>
        {
            while (await call.ReadAsync() is { } message)
            {
                received.Add(message);
                call.Learnings[Side.Enemy] = received.Count - 2;
                call.GetLearned = _ => new Learned { Decisions = 300, Randomness = 0 };
                await (message switch
                {
                    { StartTraining: not null } => call.SendStartedAsync(),
                    { Step.FinishStage: true } => call.SendAsync(new TrainerMessage
                    {
                        StageModels = new StageModels
                        {
                            Models =
                            {
                                new SideModel { Side = Side.Enemy, Onnx = ByteString.CopyFrom(9) },
                                new SideModel { Side = Side.Hero, Onnx = ByteString.CopyFrom(Model) },
                            },
                            Learnings =
                            {
                                new Learnings { Side = Side.Enemy, Count = 2, Learned = new Learned { Decisions = 9, Prediction = -3 } },
                                new Learnings { Side = Side.Hero, Count = 0 },
                            },
                        },
                    }),
                    _ => call.SendActionsAsync(
                        [.. (message.StartStage?.Deciders ?? message.Step.Deciders).Select(actor => actor.Actor)]),
                });
            }
        });
        using var client = Connect(trainer.Address);
        var start = new TrainerStart(
            3, InputVersion: 2, [new(ActorSide.Hero, InputSize: 2), new(ActorSide.Enemy, InputSize: 3)], LearningsPerPhase: 4);
        await using var session = await client.OpenAsync(start, Token);

        var none = await session.StartStageAsync(TwoGames, [], Token);
        var both = await session.StepAsync(
            new TrainerStep([], [new(1, new(7), ActorSide.Enemy, new float[] { 1, 2, 3 }), Hero(0, 4, 5)]), Token);
        var models = await session.FinishStageAsync(
            new TrainerStep([new(1, new(7), 1.2f, Ended: true), new(0, new(1), -1, Ended: true)], []), Token);

        Assert.IsEmpty(none.Actions);
        Assert.AreSequenceEqual([ActorAction.UpRight, ActorAction.Up], both.Actions);
        Assert.AreEqual((0, 1), (both.Learnings[ActorSide.Hero], both.Learnings[ActorSide.Enemy]));
        Assert.AreEqual((0, 2), (models.Learnings[ActorSide.Hero], models.Learnings[ActorSide.Enemy]));

        // What was not sent is missing, and 0 and -3 are values.
        Assert.AreEqual(
            new KeyValuePair<ActorSide, LearningFigures>(ActorSide.Enemy, new(300, 0, null)), both.Learned.Single());
        Assert.AreEqual(
            new KeyValuePair<ActorSide, LearningFigures>(ActorSide.Enemy, new(9, null, -3)), models.Learned.Single());
        Assert.AreSequenceEqual(Model, models.Onnx[ActorSide.Hero]);
        Assert.AreSequenceEqual([(byte)9], models.Onnx[ActorSide.Enemy]);
        var training = received[0].StartTraining;
        Assert.AreEqual((2, 4), (training.InputVersion, training.LearningsPerPhase));
        Assert.AreSequenceEqual([(Side.Hero, 2), (Side.Enemy, 3)], training.Sides.Select(side => (side.Side, side.InputSize)));
        Assert.AreSequenceEqual(
            [
                new Decider { Game = 1, Actor = 7, Side = Side.Enemy, Input = { 1, 2, 3 } },
                new Decider { Game = 0, Actor = 1, Side = Side.Hero, Input = { 4, 5 } },
            ],
            received[2].Step.Deciders);
        Assert.AreEqual(1.2f, received[3].Step.Completed[0].Reward);
    }

    /// <summary>Each side has to be there exactly once, in the models as in the numbers of learnings.</summary>
    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow("", "1")]
    [DataRow("2", "1")]
    [DataRow("11", "1")]
    [DataRow("12", "1")]
    [DataRow("0", "1")]
    [DataRow("1", "")]
    [DataRow("1", "11")]
    [DataRow("1", "2")]
    public async Task ModelsOfOtherSidesAreAFailureAndEndTheCall(string models, string learnings)
    {
        await using var trainer = await StartWithAnswerToStepAsync(call => call.SendAsync(new TrainerMessage
        {
            StageModels = new StageModels
            {
                Models = { models.Select(side => new SideModel { Side = (Side)(side - '0'), Onnx = ByteString.CopyFrom(Model) }) },
                Learnings = { learnings.Select(side => new Learnings { Side = (Side)(side - '0') }) },
            },
        }));
        using var client = Connect(trainer.Address);
        await using var session = await OpenStageAsync(client);

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => session.FinishStageAsync(Step, Token));

        Assert.IsNull(exception.Text);
    }

    /// <summary>The figures are there exactly when the number has risen by 1. The answer to the step before has one learning.</summary>
    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow(1, null, 0.0, 0.0, true)]
    [DataRow(2, 1, 0.0, -1e30, true)]
    [DataRow(2, null, 0.0, 0.0, false)]
    [DataRow(1, 5, 0.0, 0.0, false)]
    [DataRow(3, 5, 0.0, 0.0, false)]
    [DataRow(0, null, 0.0, 0.0, false)]
    [DataRow(2, 0, 0.0, 0.0, false)]
    [DataRow(2, -1, 0.0, 0.0, false)]
    [DataRow(2, 5, double.NaN, 0.0, false)]
    [DataRow(2, 5, 0.0, double.NegativeInfinity, false)]
    public async Task LearningsThatDoNotFitAreAFailure(
        int count, int? decisions, double randomness, double prediction, bool isValid)
    {
        await using var trainer = await ScriptedTrainer.StartAsync(async call =>
        {
            await call.ReadAsync();
            await call.SendStartedAsync();
            await call.ReadAsync();
            await call.SendActionsAsync(5, 5);
            await call.ReadAsync();
            call.Learnings[Side.Hero] = 1;
            await call.SendActionsAsync(5, 5);
            await call.ReadAsync();
            await call.SendAsync(new TrainerMessage
            {
                Actions = new Actions
                {
                    Actions_ = { 5, 5 },
                    Learnings =
                    {
                        new Learnings
                        {
                            Side = Side.Hero,
                            Count = count,
                            Learned = decisions is { } number
                                ? new Learned { Decisions = number, Randomness = randomness, Prediction = prediction }
                                : null,
                        },
                    },
                },
            });
            await call.ReadAsync();
        });
        using var client = Connect(trainer.Address);
        await using var session = await OpenStageAsync(client);
        Assert.AreEqual(new LearningFigures(256, 0.5, 0.25), (await session.StepAsync(Step, Token)).Learned[ActorSide.Hero]);

        var answer = session.StepAsync(Step, Token);

        if (!isValid)
        {
            await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => answer);
            return;
        }

        var actions = await answer;
        Assert.AreEqual(count, actions.Learnings[ActorSide.Hero]);
        Assert.AreEqual(
            decisions is { } expected ? new LearningFigures(expected, randomness, prediction) : null,
            actions.Learned.GetValueOrDefault(ActorSide.Hero));
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SignsOfLifeKeepTheTrainingAlive()
    {
        var steps = new SemaphoreSlim(0);
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(
            Model,
            (_, _) => 5,
            async message =>
            {
                await call.SendAliveAsync();
                if (message.Step is not null)
                {
                    steps.Release();
                    await call.StaySilentAsync();
                }

                return false;
            }));
        using var client = Connect(trainer.Address);
        await using var session = await client.OpenAsync(Start, Token);
        var call = await trainer.WaitForCallAsync(Token);
        await session.StartStageAsync(TwoGames, FirstDeciders, Token);
        await clock.WaitForChangeAsync(Token);
        await clock.WaitForChangeAsync(Token);

        var answer = session.StepAsync(Step, Token);
        await steps.WaitAsync(Token);
        await clock.WaitForChangeAsync(Token);
        for (var time = 0; time < 5; time++)
        {
            clock.Advance(AlmostSilent);
            await call.SendAliveAsync();
            await clock.WaitForChangeAsync(Token);
        }

        clock.Advance(AlmostSilent);
        await call.SendActionsAsync(9, 1);

        Assert.AreSequenceEqual([ActorAction.DownRight, ActorAction.Up], (await answer).Actions);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SilenceOfTwoMinutesIsAFailure()
    {
        var steps = new SemaphoreSlim(0);
        await using var trainer = await StartWithAnswerToStepAsync(async call =>
        {
            steps.Release();
            await call.StaySilentAsync();
        });
        using var client = Connect(trainer.Address);
        var session = await OpenStageAsync(client);

        var answer = session.StepAsync(Step, Token);
        await steps.WaitAsync(Token);
        clock.Advance(AlmostSilent);
        Assert.IsFalse(answer.IsCompleted);
        clock.Advance(TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => answer);
        Assert.IsNull(exception.Text);
        await session.DisposeAsync();
        await AssertEndAsync(trainer, ScriptedCallEnd.Cancelled);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task ReportedErrorComesWithItsText()
    {
        var text = new string('x', 10_000);
        await using var trainer = await StartWithAnswerToStepAsync(call => call.SendFailureAsync(text));
        using var client = Connect(trainer.Address);
        await using var session = await OpenStageAsync(client);

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => session.StepAsync(Step, Token));

        Assert.AreEqual(ErrorCodes.TrainerFailed, exception.Code);
        Assert.AreEqual(text, exception.Text);
        Assert.DoesNotContain("xx", exception.Message);

        // The call is over: another step fails too, it does not wait.
        await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => session.StepAsync(Step, Token));
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow("break")]
    [DataRow("end")]
    [DataRow("too few actions")]
    [DataRow("too many actions")]
    [DataRow("action 0")]
    [DataRow("action 10")]
    [DataRow("no learnings")]
    [DataRow("model")]
    [DataRow("empty message")]
    public async Task AnswerThatIsNoneIsAFailureWithoutText(string answer)
    {
        await using var trainer = await StartWithAnswerToStepAsync(call => answer switch
        {
            "break" => call.BreakConnectionAsync(),
            "end" => Task.CompletedTask,
            "too few actions" => call.SendActionsAsync(1),
            "too many actions" => call.SendActionsAsync(1, 2, 3),
            "action 0" => call.SendActionsAsync(1, 0),
            "action 10" => call.SendActionsAsync(1, 10),
            "no learnings" => call.SendAsync(new TrainerMessage { Actions = new Actions { Actions_ = { 1, 1 } } }),
            "model" => call.SendModelAsync(Model),
            _ => call.SendAsync(new TrainerMessage()),
        });
        using var client = Connect(trainer.Address);
        await using var session = await OpenStageAsync(client);

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => session.StepAsync(Step, Token));

        Assert.IsNull(exception.Text);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task CancelledStepEndsTheCall()
    {
        var steps = new SemaphoreSlim(0);
        await using var trainer = await StartWithAnswerToStepAsync(async call =>
        {
            steps.Release();
            await call.StaySilentAsync();
        });
        using var client = Connect(trainer.Address);
        var session = await OpenStageAsync(client);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var answer = session.StepAsync(Step, cancellation.Token);
        await steps.WaitAsync(Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => answer);
        await session.DisposeAsync();
        await session.DisposeAsync();
        await AssertEndAsync(trainer, ScriptedCallEnd.Cancelled);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task DisposingInTheMiddleOfAStageCancelsTheCall()
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, _) => 5));
        using var client = Connect(trainer.Address);
        var session = await OpenStageAsync(client);
        await session.FinishStageAsync(Step, Token);
        await session.StartStageAsync(TwoGames, FirstDeciders, Token);

        await session.DisposeAsync();

        await AssertEndAsync(trainer, ScriptedCallEnd.Cancelled);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task BusyTrainerIsReachableButNotAvailable()
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, _) => 5));
        using var client = Connect(trainer.Address);
        Assert.AreEqual(new TrainerStatus(IsReachable: true, IsBusy: false), await client.GetStatusAsync(Token));

        await using (await client.OpenAsync(Start, Token))
        {
            Assert.AreEqual(new TrainerStatus(IsReachable: true, IsBusy: true), await client.GetStatusAsync(Token));
            var exception = await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(
                () => client.OpenAsync(Start, Token));
            Assert.AreEqual(ErrorCodes.TrainerNotAvailable, exception.Code);
            Assert.Contains("busy", exception.Message);
        }

        await AssertEndAsync(trainer, ScriptedCallEnd.Cancelled);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task TrainerThatIsOffIsNotAvailableAndIsFoundAgain()
    {
        var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, _) => 5));
        var (address, port) = (trainer.Address, trainer.Port);
        using var client = Connect(address, TimeProvider.System);
        Assert.IsTrue((await client.GetStatusAsync(Token)).IsReachable);
        await trainer.DisposeAsync();

        var elapsed = Stopwatch.StartNew();
        Assert.AreEqual(new TrainerStatus(IsReachable: false, IsBusy: false), await client.GetStatusAsync(Token));
        Assert.IsLessThan(TimeSpan.FromSeconds(4), elapsed.Elapsed);
        await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(() => client.OpenAsync(Start, Token));

        await using var next = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, _) => 5), port);
        Assert.IsTrue((await client.GetStatusAsync(Token)).IsReachable);
        await using var session = await client.OpenAsync(Start, Token);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task ConnectionThatClosesAtOnceIsNotAvailable()
    {
        // As a port of Docker without a program behind it.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var closing = CloseConnectionsAsync();
        using var client = Connect($"http://{listener.LocalEndpoint}");

        Assert.IsFalse((await client.GetStatusAsync(Token)).IsReachable);
        await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(() => client.OpenAsync(Start, Token));

        await stop.CancelAsync();
        await closing;

        async Task CloseConnectionsAsync()
        {
            try
            {
                while (true)
                {
                    (await listener.AcceptTcpClientAsync(stop.Token)).Dispose();
                }
            }
            catch (OperationCanceledException)
            {
                // The end of the test.
            }
        }
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(ObjectDisposedException))]
    [DataRow(typeof(HttpRequestException))]
    public async Task ConnectionThatBreaksInTheFirstMessageIsNotAvailable(Type writeError)
    {
        using var client = Connect(new BreakingHandler(() => throw CreateError(writeError))
        {
            // .NET repeats a request whose stream was refused, without the message: it goes on and nobody answers.
            GivesReason = writeError != typeof(HttpRequestException),
        });

        await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(() => client.OpenAsync(Start, Token));
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task ConnectionThatBreaksInTheQuestionForTheStatusIsNotReachable()
    {
        using var client = Connect(new BreakingHandler(() => throw CreateError(typeof(IOException))));

        Assert.AreEqual(new TrainerStatus(IsReachable: false, IsBusy: false), await client.GetStatusAsync(Token));
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(ObjectDisposedException))]
    [DataRow(typeof(HttpRequestException))]
    public async Task ConnectionThatBreaksInALaterMessageIsAFailure(Type writeError)
    {
        using var client = Connect(new BreakingHandler(() => throw CreateError(writeError), StartedAnswer));
        await using var session = await client.OpenAsync(Start, Token);

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(
            () => session.StartStageAsync(TwoGames, FirstDeciders, Token));

        Assert.IsNull(exception.Text);
        Assert.Contains("connection broke", exception.Message);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task ConnectionThatBreaksInALargeMessageIsAFailure()
    {
        await using var trainer = await ScriptedTrainer.StartAsync(async call =>
        {
            await call.ReadAsync();
            await call.SendStartedAsync();
            await call.BreakConnectionInMessageAsync();
        });
        using var client = Connect(trainer.Address);
        await using var session = await client.OpenAsync(Start, Token);

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(
            () => session.StartStageAsync(TwoGames, [Hero(0, new float[2_000_000])], Token));

        Assert.Contains("connection broke", exception.Message);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelTogetherWithABrokenConnectionIsACancel(bool isCancelledInTheWrite)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var handler = new BreakingHandler(() =>
        {
            if (isCancelledInTheWrite)
            {
                cancellation.Cancel();
            }

            throw CreateError(typeof(IOException));
        })
        {
            GivesReason = false,
        };
        using var client = Connect(handler);

        var opening = client.OpenAsync(Start, cancellation.Token);
        await handler.Broken.WaitAsync(Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => opening);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task SilenceTogetherWithABrokenConnectionIsAFailure()
    {
        using var client = Connect(new BreakingHandler(() =>
        {
            clock.Advance(TimeSpan.FromMinutes(2));
            throw CreateError(typeof(IOException));
        }));

        var exception = await Assert.ThrowsExactlyAsync<TrainerFailedException>(() => client.OpenAsync(Start, Token));

        Assert.Contains("no sign of life", exception.Message);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task ErrorThatIsNotOfTheConnectionStaysVisible()
    {
        using var client = Connect(new BreakingHandler(() => throw new InvalidOperationException("A bug.")));

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.OpenAsync(Start, Token));

        Assert.AreEqual("A bug.", exception.Message);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task DisposingDoesNotThrowWhenTheConnectionIsBroken()
    {
        var handler = new BreakingHandler(
            () => throw CreateError(typeof(IOException)),
            StartedAnswer,
            new TrainerMessage
            {
                StageModels = new StageModels
                {
                    Models = { new SideModel { Side = Side.Hero, Onnx = ByteString.CopyFrom(Model) } },
                    Learnings = { new Learnings { Side = Side.Hero, Count = 1, Learned = new Learned { Decisions = 2 } } },
                },
            });
        using var client = Connect(handler);
        var session = await client.OpenAsync(Start, Token);
        Assert.AreSequenceEqual(Model, (await session.FinishStageAsync(Step, Token)).Onnx[ActorSide.Hero]);

        handler.Break();

        await session.DisposeAsync();
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public async Task StatusWithoutAnAnswerEndsAfterTwoSeconds()
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, _) => 5));
        trainer.AnswersStatus = false;
        using var client = Connect(trainer.Address);

        var status = client.GetStatusAsync(Token);
        clock.Advance(TimeSpan.FromSeconds(2));

        Assert.IsFalse((await status).IsReachable);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => client.GetStatusAsync(cancelled.Token));
    }

    private static DecidingActor Hero(int game, params float[] input) => new(game, new ActorId(1), ActorSide.Hero, input);

    private GrpcTrainer Connect(string address, TimeProvider? timeProvider = null) =>
        new(address, timeProvider ?? clock, NullLogger<GrpcTrainer>.Instance);

    private GrpcTrainer Connect(BreakingHandler handler) =>
        new("http://localhost", clock, NullLogger<GrpcTrainer>.Instance, handler);

    private static Exception CreateError(Type type) => type == typeof(ObjectDisposedException)
        ? new ObjectDisposedException("Http2WriteStream")
        : (Exception)Activator.CreateInstance(type, "The request was aborted.")!;

    private static Task<ScriptedTrainer> StartWithAnswerToStepAsync(Func<ScriptedCall, Task> answer) =>
        ScriptedTrainer.StartAsync(call => call.PlayAsync(
            Model,
            (_, _) => 5,
            async message =>
            {
                if (message.Step is null)
                {
                    return false;
                }

                await answer(call);
                return true;
            }));

    private async Task<ITrainerSession> OpenStageAsync(GrpcTrainer client)
    {
        var session = await client.OpenAsync(Start, Token);
        await session.StartStageAsync(TwoGames, FirstDeciders, Token);
        return session;
    }

    private async Task AssertEndAsync(ScriptedTrainer trainer, ScriptedCallEnd expected) =>
        Assert.AreEqual(expected, await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token));
}
