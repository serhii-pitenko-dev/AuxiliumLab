using AiSandBox.Decision.Application;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>What needs observations made by hand. The rules of the brain are checked with whole episodes in the tests of Host.</summary>
[TestClass]
public sealed class GoRightDecisionTests
{
    private const long Seed = 1;
    private static readonly ActorId First = new(1);
    private static readonly ActorId Second = new(2);
    private static readonly ActorId Third = new(3);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task ActorsWithDifferentBrainsDecideAsTheyWouldAlone()
    {
        // The second try of the first actor depends on its own blocked result, with a decision of another actor in between.
        Observation[][] calls =
        [
            [Observe(Third, 0, 0), Observe(First, 0, 1), Observe(Second, 2, 2)],
            [Observe(Second, 3, 2, StepResult.Moved), Observe(Third, 0, 0, StepResult.Blocked)],
            [Observe(First, 0, 1, StepResult.Blocked), Observe(Third, 0, 0, StepResult.Stayed)],
            [],
            [Observe(First, 1, 0, StepResult.Moved), Observe(Second, 3, 2, StepResult.Blocked), Observe(Third, 0, 0)],
        ];
        var together = Start(GoRight(First), Random(Third), GoRight(Second));
        var alone = new Dictionary<ActorId, IEpisodeDecisions>
        {
            [First] = Start(GoRight(First)),
            [Second] = Start(GoRight(Second)),
            [Third] = Start(Random(Third)),
        };

        foreach (var call in calls)
        {
            var expected = new List<ActorDecision>();
            foreach (var observation in call)
            {
                expected.Add(await DecideAsync(alone[observation.ActorId], observation));
            }

            Assert.AreSequenceEqual(expected, await together.DecideAsync(call, TestContext.CancellationToken));
        }
    }

    [TestMethod]
    public async Task BlockedCellIsNotTriedAgainAlsoAfterDecisionsOfAnotherActor()
    {
        var session = Start(GoRight(First), GoRight(Second));

        var first = await DecideAsync(session, Observe(First, 0, 1));
        await DecideAsync(session, Observe(Second, 2, 2));
        var second = await DecideAsync(session, Observe(First, 0, 1, StepResult.Blocked));

        // Seed 1 gives the side down.
        Assert.AreEqual((ActorAction.DownRight, ActorAction.Right), (first.Action, second.Action));
    }

    [TestMethod]
    public async Task ActorStaysWhenItsObservationsLeaveNoOpenCell()
    {
        var session = Start(GoRight(First));
        var observation = new Observation(First, new Position(0, 0), 1, null, GridWidth: 2, GridHeight: 1, VisibleCells: []);

        var first = await DecideAsync(session, observation);
        var second = await DecideAsync(session, observation with { PreviousResult = StepResult.Blocked });
        var third = await DecideAsync(session, observation with { PreviousResult = StepResult.Stayed });

        Assert.AreEqual(
            (ActorAction.Right, ActorAction.Stay, ActorAction.Stay), (first.Action, second.Action, third.Action));
    }

    [TestMethod]
    public void UnknownBrainIsRefusedAlsoNextToAKnownOne() => Assert.ThrowsExactly<ArgumentOutOfRangeException>(
        () => Start(GoRight(First), new ActorSetup(Second, ActorSide.Hero, (BrainKind)99)));

    private static ActorSetup GoRight(ActorId actor) => new(actor, ActorSide.Hero, BrainKind.GoRight);

    private static ActorSetup Random(ActorId actor) => new(actor, ActorSide.Hero, BrainKind.Random);

    private static IEpisodeDecisions Start(params ActorSetup[] actors) =>
        new DecisionService().StartEpisode(new DecisionSetup(Seed, actors));

    /// <summary>An actor on a 4x4 grid that sees only its own cell.</summary>
    private static Observation Observe(ActorId actor, int x, int y, StepResult? previousResult = null)
    {
        var position = new Position(x, y);
        return new Observation(
            actor, position, StepsLeftInTurn: 1, previousResult, GridWidth: 4, GridHeight: 4,
            [new VisibleCell(position, [new VisibleObject(GridObjectKind.Actor, Transparent: true, Passable: false)])]);
    }

    private async Task<ActorDecision> DecideAsync(IEpisodeDecisions session, Observation observation) =>
        (await session.DecideAsync([observation], TestContext.CancellationToken)).Single();
}
