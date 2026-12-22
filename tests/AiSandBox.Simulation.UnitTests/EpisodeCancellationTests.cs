using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Cancelling an episode. The limit only ends a test that would hang; no test waits for time to pass.</summary>
[TestClass]
public sealed class EpisodeCancellationTests : IDisposable
{
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(30);

    private readonly CancellationTokenSource cancellation = new();

    public required TestContext TestContext { get; init; }

    public void Dispose() => cancellation.Dispose();

    [TestMethod]
    public async Task CancelledCallRunsNothing()
    {
        var listener = new RecordingListener();
        var decisions = new ScriptedDecisionService(ActorAction.Right);
        await cancellation.CancelAsync();

        await AssertCancelledAsync(RunAsync(decisions, listener));

        Assert.IsEmpty(listener.InitialStates);
        Assert.IsEmpty(listener.Steps);
        Assert.IsEmpty(decisions.Observations);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "The brain stops when the token is cancelled")]
    [DataRow(false, DisplayName = "The brain ignores the token and answers later")]
    public async Task CancellationDuringADecisionEndsTheEpisode(bool brainStops)
    {
        var listener = new RecordingListener();
        var decisions = new HeldDecisionService();
        var run = RunAsync(decisions, listener);
        (await decisions.NextAsync(TestContext.CancellationToken)).Give(ActorAction.Right);
        var held = await decisions.NextAsync(TestContext.CancellationToken);

        await cancellation.CancelAsync();
        Assert.IsTrue(held.Token.IsCancellationRequested, "The cancellation is not passed to the brain.");
        if (brainStops)
        {
            held.Cancel();
        }

        await AssertCancelledAsync(run);
        if (!brainStops)
        {
            held.Give(ActorAction.Right);
        }

        Assert.HasCount(1, listener.Steps);
    }

    [TestMethod]
    public async Task DecisionGivenAfterTheCancellationIsDropped()
    {
        var listener = new RecordingListener();
        // The brain answers at once, but the token was cancelled meanwhile.
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Right)
        {
            OnDecide = observation =>
            {
                if (observation.PreviousResult is not null)
                {
                    cancellation.Cancel();
                }
            },
        };

        await AssertCancelledAsync(RunAsync(decisions, listener));

        Assert.HasCount(2, decisions.Observations);
        Assert.HasCount(1, listener.Steps);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "Initial state")]
    [DataRow(1, DisplayName = "First step")]
    public async Task CancellationFromTheCallersHandlingStopsBeforeTheNextStep(int cancellingStep)
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Right);
        var listener = CancellingListener(cancellingStep);

        await AssertCancelledAsync(RunAsync(decisions, listener));

        Assert.HasCount(cancellingStep, listener.Steps);
        Assert.HasCount(cancellingStep, decisions.Observations);
    }

    [TestMethod]
    [DataRow(ActorAction.Right, EpisodeOutcome.ExitReached)]
    [DataRow(ActorAction.Stay, EpisodeOutcome.TurnLimitReached)]
    public async Task CancellationWithTheLastStepKeepsTheResult(ActorAction lastAction, EpisodeOutcome outcome)
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, lastAction);

        var result = await RunAsync(decisions, CancellingListener(2), maxTurns: 1);

        Assert.IsTrue(cancellation.IsCancellationRequested);
        Assert.AreEqual(new EpisodeResult(outcome, 1, 2, 0, 1, 2), result);
    }

    private RecordingListener CancellingListener(int cancellingStep) => new()
    {
        OnStarted = () => CancelAt(0, cancellingStep),
        OnStep = step => CancelAt(step.Number, cancellingStep),
    };

    private void CancelAt(int number, int cancellingStep)
    {
        if (number == cancellingStep)
        {
            cancellation.Cancel();
        }
    }

    private Task<EpisodeResult> RunAsync(IDecisionService decisions, IEpisodeListener listener, int maxTurns = 200) =>
        Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("A.E."), MaxTurns = maxTurns },
            listener,
            cancellation.Token);

    // Throws, not ThrowsExactly: the standard exception can be a TaskCanceledException.
    private Task<OperationCanceledException> AssertCancelledAsync(Task run) => Assert.ThrowsAsync<OperationCanceledException>(
        () => run.WaitAsync(HangLimit, TestContext.CancellationToken));
}
