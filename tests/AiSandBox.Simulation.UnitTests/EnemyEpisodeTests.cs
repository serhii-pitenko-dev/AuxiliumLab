using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0014: turns, moves and the end of an episode with enemies. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class EnemyEpisodeTests
{
    private const long Seed = 3;

    /// <summary>The hero has speed 3, the enemies 2.</summary>
    private const string TwoEnemies = "E......./A......./......../.....1.2";

    private static readonly ActorId First = new(101);

    private static readonly ActorAction[] TwoTurns =
    [
        ActorAction.Right, ActorAction.Stay, ActorAction.Left, ActorAction.Left, ActorAction.Stay,
        ActorAction.Stay, ActorAction.Stay, ActorAction.Up, ActorAction.Right,
    ];

    private readonly RecordingListener listener = new();

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task HeroMakesAllItsStepsThenEveryEnemyAllOfItsOwn()
    {
        var decisions = new ScriptedDecisionService(TwoTurns);

        var result = await RunAsync(TwoEnemies, decisions, maxTurns: 2);

        AssertSteps(
            "1 1 actor 1 Right Moved 1 to (1, 2)",
            "2 1 actor 1 Stay Stayed",
            "3 1 actor 101 Left Moved 101 to (4, 0)",
            "4 1 actor 101 Left Moved 101 to (3, 0)",
            "5 1 actor 102 Stay Stayed",
            "6 2 actor 1 Stay Stayed",
            "7 2 actor 101 Stay Stayed",
            "8 2 actor 102 Up Moved 102 to (7, 1)",
            "9 2 actor 102 Right Blocked");
        Assert.AreSequenceEqual([3, 2, 2, 1, 2, 3, 2, 2, 1], decisions.Observations.Select(item => item.StepsLeftInTurn));
        StepResult?[] previous =
        [
            null, StepResult.Moved, null, StepResult.Moved, null,
            StepResult.Stayed, StepResult.Moved, StepResult.Stayed, StepResult.Moved,
        ];
        Assert.AreSequenceEqual(previous, decisions.Observations.Select(item => item.PreviousResult));
        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.TurnLimitReached, 2, 3, 0, Seed, 1) { AllSteps = 9 }, result);
    }

    [TestMethod]
    public async Task SessionGetsEveryActorWithItsOwnSettings()
    {
        // The enemies are not in the order of their ids.
        var decisions = new ScriptedDecisionService(ActorAction.Stay, ActorAction.Stay, ActorAction.Stay);

        await RunAsync("A..2.1.E", decisions, maxTurns: 1, radius: 7);

        ActorSetup[] expected =
        [
            new(new ActorId(1), ActorSide.Hero, BrainKind.Random) { Speed = 3, VisionRadius = 7 },
            new(First, ActorSide.Enemy, BrainKind.Chaser) { Speed = 2, VisionRadius = 7 },
            new(new ActorId(102), ActorSide.Enemy, BrainKind.Chaser) { Speed = 2, VisionRadius = 7 },
        ];
        Assert.AreSequenceEqual(expected, decisions.Setups.Single().Actors);
    }

    [TestMethod]
    [DataRow("A..#1.E", ActorAction.Left, 0, DisplayName = "Block")]
    [DataRow("A..1.E", ActorAction.Up, 0, DisplayName = "Edge")]
    [DataRow("A..1E", ActorAction.Right, 0, DisplayName = "Exit")]
    [DataRow("A..12.E", ActorAction.Right, 1, DisplayName = "Other enemy")]
    public async Task EnemyIsBlocked(string world, ActorAction action, int blockedByEnemy)
    {
        // A wall in a row would close the way to the exit.
        var decisions = new ScriptedDecisionService(ActorAction.Stay, action, ActorAction.Stay, ActorAction.Stay);

        var result = await RunAsync($"{world}/{new string('.', world.Length)}", decisions, maxTurns: 1);

        var step = listener.Steps[1];
        Assert.AreEqual((First, StepResult.Blocked, 0), (step.ActorId, step.Result, step.Changes.Count));
        Assert.AreEqual(
            (1, 0, blockedByEnemy), (result.Steps, result.BlockedSteps, result.EnemyStepsBlockedByEnemy));
        Assert.AreEqual(decisions.Observations[1].Position, decisions.Observations[2].Position);
    }

    [TestMethod]
    public async Task EnemyCanEnterACellThatAnotherOneHasLeft()
    {
        var decisions = new ScriptedDecisionService(
            ActorAction.Stay, ActorAction.Right, ActorAction.Right, ActorAction.Left, ActorAction.Left);

        await RunAsync("A...1..2.E/..........", decisions, maxTurns: 1);

        AssertSteps(
            "1 1 actor 1 Stay Stayed",
            "2 1 actor 101 Right Moved 101 to (5, 1)",
            "3 1 actor 101 Right Moved 101 to (6, 1)",
            "4 1 actor 102 Left Blocked",
            "5 1 actor 102 Left Blocked");

        listener.Steps.Clear();
        await RunAsync(
            "A..12..E",
            new ScriptedDecisionService(
                ActorAction.Stay, ActorAction.Left, ActorAction.Stay, ActorAction.Left, ActorAction.Left),
            maxTurns: 1);

        Assert.AreEqual("4 1 actor 102 Left Moved 102 to (3, 0)", TextWorld.Describe(listener.Steps[3]));
    }

    /// <summary>In all cases a further decision would fail: there is none.</summary>
    [TestMethod]
    public async Task EnemyThatEntersTheCellOfTheHeroEndsTheEpisodeAtOnce()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Stay, ActorAction.Left, ActorAction.Left);

        var result = await RunAsync("A.1.2E", decisions, maxTurns: 5);

        Assert.AreEqual("3 1 actor 101 Left Moved 101 to (0, 0)", TextWorld.Describe(listener.Steps[^1]));
        Assert.AreEqual(
            new EpisodeResult(EpisodeOutcome.Caught, 1, 1, 0, Seed, 5) { AllSteps = 3, CaughtBy = First, CaughtByNumber = 1 }, result);
    }

    [TestMethod]
    public async Task HeroThatEntersTheCellOfAnEnemyIsCaughtInTheMiddleOfItsTurn()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Right);

        var result = await RunAsync("A.2.1E", decisions, maxTurns: 5);

        Assert.AreEqual("2 1 actor 1 Right Moved 1 to (2, 0)", TextWorld.Describe(listener.Steps[^1]));
        Assert.AreEqual(
            new EpisodeResult(EpisodeOutcome.Caught, 1, 2, 0, Seed, 5) 
            {
                AllSteps = 2, CaughtBy = new ActorId(102), CaughtByNumber = 2, WalkedIntoEnemy = true,
            }, result);
    }

    /// <summary>Spec 0021, requirement 12: only what the hero saw before the step counts.</summary>
    [TestMethod]
    [DataRow("A1.E", 0, false, ActorAction.Right)]
    [DataRow("A1.E", 1, true, ActorAction.Right)]
    [DataRow("A1.E", EpisodeLimits.WholeMapVision, true, ActorAction.Right)]
    [DataRow("A.1E", 1, true, ActorAction.Right, ActorAction.Right, DisplayName = "Seen only after the first step")]
    // Diagonal: further away than 1.
    [DataRow("A../.1E", 1, false, ActorAction.DownRight)]
    [DataRow("A../.1E", 2, true, ActorAction.DownRight)]
    [DataRow("A.1.E", 5, false, ActorAction.Stay, ActorAction.Left, ActorAction.Left, DisplayName = "The enemy comes")]
    public async Task HeroWalksOnlyIntoAnEnemyThatItSees(string world, int radius, bool expected, params ActorAction[] actions)
    {
        var result = await RunAsync(world, new ScriptedDecisionService(actions), maxTurns: 1, radius);

        Assert.AreEqual((EpisodeOutcome.Caught, expected), (result.Outcome, result.WalkedIntoEnemy));
    }

    [TestMethod]
    public async Task CellThatAnEnemyHasLeftIsFree()
    {
        var decisions = new ScriptedDecisionService(
            ActorAction.Stay, ActorAction.Up, ActorAction.Stay, ActorAction.Right, ActorAction.Stay, ActorAction.Stay);

        var result = await RunAsync("..../A1.E", decisions, maxTurns: 2);

        Assert.AreEqual((EpisodeOutcome.TurnLimitReached, false), (result.Outcome, result.WalkedIntoEnemy));
    }

    [TestMethod]
    public async Task HeroOnTheExitNextToAnEnemyHasWon()
    {
        var result = await RunAsync("AE1", new ScriptedDecisionService(ActorAction.Right), maxTurns: 1);

        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.ExitReached, 1, 1, 0, Seed, 1), result);
    }

    [TestMethod]
    public async Task ResultCountsTheStepsOfTheHeroAndAllSteps()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Stay, ActorAction.Stay, ActorAction.Left);

        var result = await RunAsync("1.A2.E", decisions, maxTurns: 5);

        Assert.AreEqual(
            (EpisodeOutcome.Caught, 1, 3, new ActorId(102)), (result.Outcome, result.Steps, result.AllSteps, result.CaughtBy));
    }

    /// <summary>The first read of all comes after the end.</summary>
    [TestMethod]
    [DataRow(2)]
    [DataRow(EpisodeLimits.WholeMapVision)]
    public async Task ObservationThatIsReadLateIsThatOfItsMoment(int radius)
    {
        var atOnce = new List<string>();
        var early = new ScriptedDecisionService(TwoTurns) { OnDecide = observation => atOnce.Add(Describe(observation)) };
        var late = new ScriptedDecisionService(TwoTurns);

        await RunAsync(TwoEnemies, early, maxTurns: 2, radius);
        await RunAsync(TwoEnemies, late, maxTurns: 2, radius);

        Assert.AreSequenceEqual(atOnce, late.Observations.Select(Describe));
        if (radius == EpisodeLimits.WholeMapVision)
        {
            string[] expected =
            [
                "E......./A......./......../.....1.2", "E......./.A....../......../.....1.2",
                "E......./.A....../......../.....1.2", "E......./.A....../......../....1..2",
                "E......./.A....../......../...1...2", "E......./.A....../......../...1...2",
                "E......./.A....../......../...1...2", "E......./.A....../......../...1...2",
                "E......./.A....../.......2/...1....",
            ];
            Assert.AreSequenceEqual(expected, late.Observations.Select(TextWorld.Draw));
        }
    }

    [TestMethod]
    public async Task ActorsSeeOnlyWhatIsInTheirOwnSightWithItsId()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Stay, ActorAction.Stay, ActorAction.Stay);

        await RunAsync("1.A.2..E", decisions, maxTurns: 1, radius: 2);

        Assert.AreSequenceEqual(
            ["(0, 0) Enemy 101; (2, 0) Actor 1; (4, 0) Enemy 102", "(0, 0) Enemy 101; (2, 0) Actor 1", "(2, 0) Actor 1; (4, 0) Enemy 102"],
            decisions.Observations.Select(DescribeActors));
        Assert.IsTrue(decisions.Observations[0].VisibleCells.SelectMany(cell => cell.Objects)
            .All(item => item.Transparent && !item.Passable));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(EpisodeLimits.WholeMapVision)]
    public void AfterBeingCaughtBothAreInOneCell(int radius)
    {
        var setup = CreateSetup("A1.E", maxTurns: 1, radius);
        var episode = new Episode(new World(setup.InitialState!), setup);

        episode.Apply(ActorAction.Right);

        Assert.AreEqual(EpisodeOutcome.Caught, episode.Result?.Outcome);
        Assert.AreEqual("(1, 0) Actor 1 Enemy 101", DescribeActors(episode.Observe()));
    }

    private static string DescribeActors(Observation observation) => string.Join("; ", observation.VisibleCells
        .Where(cell => cell.Objects.Any(item => item.Id is not null))
        .Select(cell => $"{Describe(cell.Position)} {string.Join(' ', cell.Objects.Select(item => $"{item.Kind} {item.Id?.Value}"))}"));

    private static string Describe(Observation observation) => string.Join("; ", observation.VisibleCells.Select(
        cell => $"{Describe(cell.Position)}{string.Concat(cell.Objects)}"));

    private static string Describe(Position position) => $"({position.X}, {position.Y})";

    private static EpisodeSetup CreateSetup(string world, int maxTurns, int radius) => new()
    {
        Seed = Seed,
        InitialState = TextWorld.Parse(world),
        MaxTurns = maxTurns,
        VisionRadius = radius,
        Enemies = new EnemySettings { VisionRadius = radius },
    };

    private Task<EpisodeResult> RunAsync(string world, IDecisionService decisions, int maxTurns, int radius = 5) =>
        Episodes.RunAsync(decisions, CreateSetup(world, maxTurns, radius), listener, TestContext.CancellationToken);

    private void AssertSteps(params string[] expected) =>
        Assert.AreSequenceEqual(expected, listener.Steps.Select(TextWorld.Describe));
}
