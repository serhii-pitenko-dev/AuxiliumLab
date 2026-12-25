using AiSandBox.Decision.Application;
using AiSandBox.Simulation.Contracts;
using static AiSandBox.Decision.UnitTests.DrawnObservations;

namespace AiSandBox.Decision.UnitTests;

/// <summary>Spec 0014, requirement 10. How observations are written: <see cref="DrawnObservations"/>.</summary>
[TestClass]
public sealed class ChaserTests
{
    private const long Seed = 11;

    private readonly IEpisodeDecisions session = Start(BrainKind.Chaser);

    /// <summary>The same sequence of numbers. A random step of the Chaser takes the next one of it.</summary>
    private readonly IEpisodeDecisions random = Start(BrainKind.Random);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("1.A", ActorAction.Right)]
    [DataRow("1#A/...", ActorAction.DownRight, DisplayName = "Around a block")]
    [DataRow("1#A/???", ActorAction.DownRight, DisplayName = "Unknown cells are free")]
    [DataRow("12A/...", ActorAction.DownRight, DisplayName = "Around another enemy")]
    [DataRow("1EA/...", ActorAction.DownRight, DisplayName = "Around the exit")]
    [DataRow("1..../...../....A", ActorAction.Right, DisplayName = "The first of several equal moves")]
    [DataRow("....A/...../1....", ActorAction.Right, DisplayName = "The first of several equal moves, upwards")]
    public async Task GoesTheShortestWayToTheVisibleHero(string observation, ActorAction expected) =>
        Assert.AreEqual(expected, await DecideAsync(OfEnemy(observation)));

    [TestMethod]
    public async Task GoesToTheLastSeenPlaceAndThenAtRandom()
    {
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("1..A.")));
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("?1??.", 2, StepResult.Moved)));
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("??1?.", 1, StepResult.Moved)));

        await AssertRandomAsync(OfEnemy("???1.", 3, StepResult.Moved));

        // The place is forgotten, also when the enemy is somewhere else.
        await AssertRandomAsync(OfEnemy("??1..", 2, StepResult.Moved));
    }

    [TestMethod]
    public async Task FollowsTheHeroThatIsVisibleAgainFromTheLastSeenPlace()
    {
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("1A?/#??")));
        Assert.AreEqual(ActorAction.DownRight, await DecideAsync(OfEnemy(".1./#.A", 2, StepResult.Moved)));
    }

    [TestMethod]
    public async Task PlaceWithoutAWayIsForgotten()
    {
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("1..A")));
        await AssertRandomAsync(OfEnemy("1#??", 2, StepResult.Moved));
        await AssertRandomAsync(OfEnemy("1..?", 1, StepResult.Moved));
    }

    /// <summary>Only such steps take a number: the later ones are the next numbers.</summary>
    [TestMethod]
    public async Task WithoutAHeroOrAWayTheStepIsTheNextRandomOne()
    {
        await AssertRandomAsync(OfEnemy("1../..."));
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("1.A/...")));
        await AssertRandomAsync(OfEnemy("12A/###"));
        await AssertRandomAsync(OfEnemy("1EA/###"));
    }

    [TestMethod]
    public async Task CellOfABlockedMoveIsClosedOnlyForTheRestOfTheTurn()
    {
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("1..A/..../....", 3)));

        // It sees nothing in (1, 2), and then nothing in (1, 1) either.
        Assert.AreEqual(ActorAction.DownRight, await DecideAsync(OfEnemy("1???/????/????", 2, StepResult.Blocked)));
        Assert.AreEqual(ActorAction.Down, await DecideAsync(OfEnemy("1???/????/????", 1, StepResult.Blocked)));

        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfEnemy("1???/????/????", 3, StepResult.Blocked)));
    }

    [TestMethod]
    public async Task EveryEnemyHasItsOwnMemory()
    {
        var both = new DecisionService().StartEpisode(new DecisionSetup(
            Seed, [CreateActor('1', BrainKind.Chaser), CreateActor('2', BrainKind.Chaser)]));
        var second = OfEnemy("1....") with { ActorId = GetId('2') };
        var alone = new DecisionService().StartEpisode(new DecisionSetup(Seed, [CreateActor('2', BrainKind.Random)]));

        var decisions = await both.DecideAsync([OfEnemy("1...A"), second], TestContext.CancellationToken);
        Assert.AreEqual(ActorAction.Right, decisions[0].Action);
        Assert.AreEqual((await alone.DecideAsync([second], TestContext.CancellationToken))[0], decisions[1]);

        decisions = await both.DecideAsync([second, OfEnemy("?1???", 2, StepResult.Moved)], TestContext.CancellationToken);
        Assert.AreEqual((await alone.DecideAsync([second], TestContext.CancellationToken))[0], decisions[0]);
        Assert.AreEqual(ActorAction.Right, decisions[1].Action);
    }

    private static IEpisodeDecisions Start(BrainKind brain) =>
        new DecisionService().StartEpisode(new DecisionSetup(Seed, [CreateActor('1', brain)]));

    private static ActorSetup CreateActor(char sign, BrainKind brain) => new(GetId(sign), ActorSide.Enemy, brain);

    private async Task AssertRandomAsync(Observation observation) => Assert.AreEqual(
        (await random.DecideAsync([observation], TestContext.CancellationToken)).Single().Action, await DecideAsync(observation));

    private async Task<ActorAction> DecideAsync(Observation observation) =>
        (await session.DecideAsync([observation], TestContext.CancellationToken)).Single().Action;
}
