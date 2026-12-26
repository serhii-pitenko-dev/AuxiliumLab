using AiSandBox.Decision.Application;
using AiSandBox.Simulation.Contracts;
using static AiSandBox.Decision.UnitTests.DrawnObservations;

namespace AiSandBox.Decision.UnitTests;

/// <summary>
/// Spec 0014, requirement 11, and that a model of version 1 does not see enemies. How observations are written:
/// <see cref="DrawnObservations"/>.
/// </summary>
[TestClass]
public sealed class GoRightWithEnemiesTests
{
    /// <summary>Seed 1 gives the side down.</summary>
    private readonly IEpisodeDecisions session = new DecisionService().StartEpisode(
        new DecisionSetup(1, [new ActorSetup(GetId('A'), ActorSide.Hero, BrainKind.GoRight)]));

    public required TestContext TestContext { get; init; }

    /// <summary>The zone is x 2 to 6 and y 2 to 6. Below it a way with 8 moves is left, the same as without the enemy.</summary>
    [TestMethod]
    [DataRow('1', ActorAction.DownRight)]
    [DataRow('.', ActorAction.Right)]
    public async Task GoesAroundTheClosedZone(char enemy, ActorAction expected) => Assert.AreEqual(
        expected, await DecideAsync(OfHero($"........./........./....{enemy}..../A.......E/........./........./.........")));

    [TestMethod]
    [DataRow("..A.1....E", ActorAction.Left, DisplayName = "Back in a corridor")]
    [DataRow("A.1......E", ActorAction.Stay, DisplayName = "Nowhere to go")]
    [DataRow("....../A.1.../......", ActorAction.Stay, DisplayName = "Its own cell wins a tie")]
    [DataRow("....../.A.1../......", ActorAction.Left, DisplayName = "The first of several equal cells")]
    [DataRow("A...1....E", ActorAction.Stay, DisplayName = "Outside the zone without a way")]
    [DataRow("..#.../.A#1../.##...", ActorAction.Stay, DisplayName = "No way for the enemy, its own cell wins")]
    public async Task Retreats(string observation, ActorAction expected) =>
        Assert.AreEqual(expected, await DecideAsync(OfHero(observation)));

    [TestMethod]
    [DataRow(3, ActorAction.DownRight)]
    [DataRow(2, ActorAction.DownRight)]
    [DataRow(1, ActorAction.Stay)]
    public async Task PassesAnEnemyOnlyWhenTheExitIsReachedInThisTurn(int stepsLeft, ActorAction expected) =>
        Assert.AreEqual(expected, await DecideAsync(OfHero("A1E/...", stepsLeft)));

    /// <summary>All neighbours are unknown. Without an enemy it would try the one with the greatest X.</summary>
    [TestMethod]
    [DataRow('1', ActorAction.Down)]
    [DataRow('.', ActorAction.DownRight)]
    public async Task DoesNotTryAnUnknownCellInTheZone(char enemy, ActorAction expected) => Assert.AreEqual(
        expected, await DecideAsync(OfHero($"??????/??????/?A??{enemy}?/??????/??????")));

    [TestMethod]
    public async Task HasItsOldTargetAgainAfterTheRetreat()
    {
        const string hidden = "...??/...??/A..??/...??/...??";
        const string later = "A..??/...??/...??/...??/...??";

        // The target is (2, 0).
        Assert.AreEqual(ActorAction.DownRight, await DecideAsync(OfHero(hidden)));
        Assert.AreEqual(ActorAction.Left, await DecideAsync(OfHero("...??/...??/..1??/.A.??/...??", 2, StepResult.Moved)));

        // A new one would be (2, 2), and the first move down-right.
        Assert.AreEqual(ActorAction.Down, await DecideAsync(OfHero(later, 1, StepResult.Moved)));
    }

    [TestMethod]
    public async Task EnemyThatHasLeftItsSightClosesNothing()
    {
        Assert.AreEqual(ActorAction.Left, await DecideAsync(OfHero("..A.1?????")));
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfHero(".A.???????", 2, StepResult.Moved)));
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfHero("..A.??????", 1, StepResult.Moved)));
        Assert.AreEqual(ActorAction.Right, await DecideAsync(OfHero("?..A??????", 3, StepResult.Moved)));
    }

    [TestMethod]
    public void InputOfVersion1IsTheSameWithAndWithoutEnemies()
    {
        var inputs = new ModelInputs();
        var size = inputs.GetSize(ModelInputVersion.WithoutEnemies, 2);
        var (with, without) = (new float[size], new float[size]);

        Start().Write(OfHero("..1../2A.#E/....."), with);
        Start().Write(OfHero("...../.A.#E/....."), without);

        Assert.AreSequenceEqual(without, with);

        IModelInput Start() => inputs.StartEpisode(ModelInputVersion.WithoutEnemies, ActorSide.Hero, 2, 3);
    }

    private async Task<ActorAction> DecideAsync(Observation observation) =>
        (await session.DecideAsync([observation], TestContext.CancellationToken)).Single().Action;
}
