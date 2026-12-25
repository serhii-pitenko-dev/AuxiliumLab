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
    private static readonly TrainerStart Start = new(Seed: -7, InputVersion: 1, InputSize: 2);
    private static readonly TrainerStage TwoGames = new(Games: 2, StepsPerGame: 3);
    private static readonly float[] FirstInputs = [0, 1, 0.5f, 0.25f];
    private static readonly TrainerStep Step = new(
        new float[] { 1, 2, 3, 4 }, new[] { 0.5f, -1 }, new[] { false, true }, new float[] { 5, 6 });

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
            (decision, game) => 1 + decision + game,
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
                    [ActorAction.Up, ActorAction.Down], await session.StartStageAsync(TwoGames, FirstInputs, Token));
                Assert.AreSequenceEqual([ActorAction.Down, ActorAction.Left], await session.StepAsync(Step, Token));
                Assert.AreSequenceEqual(Model, await session.FinishStageAsync(Step, Token));
            }
        }

        var end = await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token);
        Assert.AreEqual(ScriptedCallEnd.ClosedByHost, end);
        var step = new Step { Inputs = { 1, 2, 3, 4 }, Rewards = { 0.5f, -1 }, Ended = { false, true }, LastInputs = { 5, 6 } };
        var lastStep = step.Clone();
        lastStep.FinishStage = true;
        HostMessage[] stageMessages =
        [
            new() { StartStage = new StartStage { Games = 2, StepsPerGame = 3, Inputs = { FirstInputs } } },
            new() { Step = step },
            new() { Step = lastStep },
        ];
        Assert.AreSequenceEqual(
            [
                new() { StartTraining = new StartTraining { Seed = -7, InputVersion = 1, InputSize = 2 } },
                .. stageMessages,
                .. stageMessages,
            ],
            received);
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
        await session.StartStageAsync(TwoGames, FirstInputs, Token);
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

        Assert.AreSequenceEqual([ActorAction.DownRight, ActorAction.Up], await answer);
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
        await session.StartStageAsync(TwoGames, FirstInputs, Token);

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
            () => session.StartStageAsync(TwoGames, FirstInputs, Token));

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
            () => session.StartStageAsync(TwoGames, new float[2_000_000], Token));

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
            new TrainerMessage { StageModel = new StageModel { Onnx = ByteString.CopyFrom(Model) } });
        using var client = Connect(handler);
        var session = await client.OpenAsync(Start, Token);
        Assert.AreSequenceEqual(Model, await session.FinishStageAsync(Step, Token));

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
        await session.StartStageAsync(TwoGames, FirstInputs, Token);
        return session;
    }

    private async Task AssertEndAsync(ScriptedTrainer trainer, ScriptedCallEnd expected) =>
        Assert.AreEqual(expected, await (await trainer.WaitForCallAsync(Token)).Ended.WaitAsync(Token));
}
