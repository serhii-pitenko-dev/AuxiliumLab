using AiSandBox.Decision.Application;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

[TestClass]
public sealed class DecisionServiceTests
{
    private const long Seed = 42;
    private static readonly ActorId First = new(1);
    private static readonly ActorId Second = new(2);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task RandomBrainGivesOneKnownActionForEveryActor()
    {
        var session = Start(Seed, First, Second);

        var decisions = await session.DecideAsync([Observe(Second), Observe(First)], TestContext.CancellationToken);

        CollectionAssert.AreEquivalent(
            new[] { First, Second }, decisions.Select(decision => decision.ActorId).ToArray());
        Assert.IsTrue(decisions.All(decision => Enum.IsDefined(decision.Action)));
    }

    [TestMethod]
    public async Task RandomBrainChoosesEveryActionWithEqualProbability()
    {
        const int count = 90_000;

        var actions = await PlayAsync(Start(Seed, First), First, count);

        foreach (var action in Enum.GetValues<ActorAction>())
        {
            var share = (double)actions.Count(item => item == action) / count;
            Assert.IsInRange(0.105, 0.117, share, $"Share of {action}");
        }
    }

    [TestMethod]
    public async Task SameSetupGivesTheSameActionsAndAnotherSeedOthers()
    {
        var first = Start(Seed, First);
        var second = Start(Seed, First);

        var expected = await PlayAsync(first, First, 100);

        CollectionAssert.AreEqual(expected, await PlayAsync(second, First, 100));
        CollectionAssert.AreNotEqual(expected, await PlayAsync(Start(Seed + 1, First), First, 100));
    }

    [TestMethod]
    public async Task EveryActorHasItsOwnSequence()
    {
        var both = Start(Seed, First, Second);
        var firstActions = new List<ActorAction>();
        var secondActions = new List<ActorAction>();
        for (var step = 0; step < 100; step++)
        {
            firstActions.AddRange(await PlayAsync(both, First, 1));
            secondActions.AddRange(await PlayAsync(both, Second, 1));
        }

        CollectionAssert.AreNotEqual(firstActions, secondActions);
        // The other actor changes nothing.
        CollectionAssert.AreEqual(await PlayAsync(Start(Seed, First), First, 100), firstActions);
        CollectionAssert.AreEqual(await PlayAsync(Start(Seed, Second), Second, 100), secondActions);
    }

    [TestMethod]
    public async Task RandomBrainDoesNotLookAtTheMap()
    {
        var expected = await PlayAsync(Start(Seed, First), First, 100);
        var other = new Observation(
            First, new Position(4, 2), StepsLeftInTurn: 1, StepResult.Blocked, GridWidth: 9, GridHeight: 5,
            [new VisibleCell(new Position(4, 2), [new VisibleObject(GridObjectKind.Actor, Transparent: true, Passable: false)])]);

        CollectionAssert.AreEqual(expected, await PlayAsync(Start(Seed, First), First, 100, other));
    }

    private static IEpisodeDecisions Start(long seed, params ActorId[] actors) => new DecisionService().StartEpisode(
        new DecisionSetup(seed, [.. actors.Select(actor => new ActorSetup(actor, ActorSide.Hero, BrainKind.Random))]));

    private static Observation Observe(ActorId actor) => new(
        actor,
        new Position(0, 0),
        StepsLeftInTurn: 3,
        PreviousResult: null,
        GridWidth: 2,
        GridHeight: 1,
        VisibleCells: []);

    private async Task<ActorAction[]> PlayAsync(
        IEpisodeDecisions session, ActorId actor, int count, Observation? observation = null)
    {
        Observation[] observations = [observation ?? Observe(actor)];
        var actions = new ActorAction[count];
        for (var index = 0; index < count; index++)
        {
            actions[index] = (await session.DecideAsync(observations, TestContext.CancellationToken)).Single().Action;
        }

        return actions;
    }
}
