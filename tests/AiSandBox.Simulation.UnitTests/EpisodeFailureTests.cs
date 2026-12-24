using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Wrong decisions and exceptions. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class EpisodeFailureTests
{
    private readonly RecordingListener listener = new();

    public required TestContext TestContext { get; init; }

    /// <summary>The decisions for actor 1 that are wrong.</summary>
    public static IEnumerable<TestDataRow<ActorDecision[]?>> WrongDecisions =>
    [
        new([]) { DisplayName = "No decision" },
        new(null) { DisplayName = "No list of decisions" },
        new([Decision(1, ActorAction.Up), Decision(1, ActorAction.Up)]) { DisplayName = "Two decisions for the actor" },
        new([Decision(1, ActorAction.Up), Decision(2, ActorAction.Up)]) { DisplayName = "One more for another actor" },
        new([Decision(2, ActorAction.Up)]) { DisplayName = "Only for another actor" },
        new([Decision(1, 0)]) { DisplayName = "Action 0" },
        new([Decision(1, (ActorAction)10)]) { DisplayName = "Unknown action" },
    ];

    [TestMethod]
    [DynamicData(nameof(WrongDecisions))]
    public async Task WrongDecisionIsATypedErrorAndIsNotApplied(ActorDecision[]? wrong)
    {
        var number = 0;
        var decisions = new DelegateDecisionService(
            _ => ValueTask.FromResult<IReadOnlyList<ActorDecision>>(++number == 1 ? [Decision(1, ActorAction.Up)] : wrong!));

        var exception = await Assert.ThrowsExactlyAsync<InvalidDecisionException>(() => RunAsync(decisions));

        Assert.AreEqual(ErrorCodes.InvalidDecision, exception.Code);
        Assert.AreEqual(2, number);
        Assert.HasCount(1, listener.Steps);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Thrown at once")]
    [DataRow(true, DisplayName = "Thrown later")]
    public async Task ExceptionOfTheBrainReachesTheCallerUnchanged(bool later)
    {
        var expected = new InvalidOperationException("planned failure");
        var started = new TaskCompletionSource();
        var decisions = new DelegateDecisionService(_ => later ? FailLaterAsync() : throw expected);

        var run = RunAsync(decisions);
        started.SetResult();
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => run);

        Assert.AreSame(expected, exception);
        Assert.IsEmpty(listener.Steps);

        async ValueTask<IReadOnlyList<ActorDecision>> FailLaterAsync()
        {
            await started.Task;
            throw expected;
        }
    }

    [TestMethod]
    public async Task ExceptionAtTheStartOfTheSessionReachesTheCallerUnchanged()
    {
        var expected = new InvalidOperationException("planned failure");

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => RunAsync(new FailingDecisionService(expected)));

        Assert.AreSame(expected, exception);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "Initial state")]
    [DataRow(1, DisplayName = "First step")]
    [DataRow(2, DisplayName = "Step into the exit")]
    public async Task ExceptionOfTheCallersHandlingReachesTheCallerUnchanged(int failingStep)
    {
        var expected = new InvalidOperationException("planned failure");
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Right);
        var failing = new RecordingListener
        {
            OnStarted = () => ThrowAt(0),
            OnStep = step => ThrowAt(step.Number),
        };

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => RunAsync(decisions, failing));

        Assert.AreSame(expected, exception);
        Assert.HasCount(failingStep, failing.Steps);

        void ThrowAt(int number)
        {
            if (number == failingStep)
            {
                throw expected;
            }
        }
    }

    private static ActorDecision Decision(int actor, ActorAction action) => new(new ActorId(actor), action);

    private Task<EpisodeResult> RunAsync(IDecisionService decisions, IEpisodeListener? ownListener = null) =>
        Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("..../A.E.") },
            ownListener ?? listener,
            TestContext.CancellationToken);

    private sealed class FailingDecisionService(Exception exception) : IDecisionService
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => throw exception;
    }
}
