using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0009: what a brain gets of the visible cells. Which cells they are: <see cref="FieldOfViewTests"/>.</summary>
[TestClass]
public sealed class VisionTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>Of a case that an episode can start from the observation has the cells of the picture, with their objects.</summary>
    [TestMethod]
    public async Task ObservationOfEveryReadyMapHasTheCellsOfThePicture()
    {
        Assert.IsGreaterThanOrEqualTo(8, VisionCases.Drawn.Count(vision => vision.IsReadyMap));
        foreach (var vision in VisionCases.All)
        {
            var state = new WorldState(vision.Width, vision.Height,
            [
                new(GridObjectKind.Actor, 1, vision.Actor),
                .. vision.Targets.Select((cell, index) => new GridObjectState(GridObjectKind.Exit, 2 + index, cell)),
                .. vision.Blocks.Select((cell, index) => new GridObjectState(GridObjectKind.Block, 100 + index, cell)),
            ]);
            var decisions = new ScriptedDecisionService(ActorAction.Stay);
            var playing = RunAsync(decisions, state, vision.Radius, maxTurns: 1);
            if (!vision.IsReadyMap)
            {
                await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => playing);
                continue;
            }

            await playing;

            var cells = decisions.Observations.Single().VisibleCells;
            AssertCells(vision.Visible, cells, vision.Name);
            foreach (var cell in cells)
            {
                GridObjectKind[] kinds =
                [
                    .. state.Objects.Where(item => item.Position == cell.Position).Select(item => item.Kind),
                ];
                Assert.AreSequenceEqual(kinds, cell.Objects.Select(item => item.Kind), $"{vision.Name}, {cell.Position}");
            }
        }
    }

    /// <summary>The cell is too far to be seen with radius 1, but the actor passes between the two blocks.</summary>
    [TestMethod]
    public async Task ActorMovesIntoADiagonalCellThatItDoesNotSee()
    {
        var decisions = new ScriptedDecisionService(ActorAction.UpRight, ActorAction.Stay);
        var listener = new RecordingListener();

        await RunAsync(decisions, TextWorld.Parse("#../A#E"), radius: 1, maxTurns: 1, listener);

        AssertCells([new(0, 0), new(1, 0), new(0, 1)], decisions.Observations[0].VisibleCells);
        Assert.AreEqual("1 1 actor 1 UpRight Moved 1 to (1, 1)", TextWorld.Describe(listener.Steps[0]));
        Assert.AreEqual(new Position(1, 1), decisions.Observations[1].Position);
    }

    [TestMethod]
    public async Task ExitBehindABlockIsFoundInNoWayUntilItIsVisible()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Down, ActorAction.Right, ActorAction.UpRight);

        await RunAsync(decisions, TextWorld.Parse("A#E/..."), radius: 5);

        var (hidden, seen) = (decisions.Observations[0].VisibleCells, decisions.Observations[1].VisibleCells);
        AssertCells([new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(1, 1)], hidden);
        Assert.IsFalse(hidden.Any(HasExit));
        Assert.IsFalse(Enumerable.Range(0, hidden.Count).Any(index => HasExit(hidden[index])));
        AssertCells([new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(1, 1), new(2, 1)], seen);
        Assert.AreEqual(new Position(2, 1), seen.Single(HasExit).Position);
        Assert.AreEqual(new Position(2, 1), seen[5].Position);
        Assert.IsTrue(HasExit(seen[5]));

        static bool HasExit(VisibleCell cell) => cell.Objects.Any(item => item.Kind == GridObjectKind.Exit);
    }

    [TestMethod]
    public async Task ActorThatSeesOnlyItsCellStillKnowsTheResultOfItsStep()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Down, ActorAction.Stay);

        await RunAsync(decisions, TextWorld.Parse("A#E/..."), radius: 0, maxTurns: 1);

        var second = decisions.Observations[1];
        Assert.AreEqual((StepResult.Blocked, new Position(0, 1), 2), (second.PreviousResult, second.Position, second.StepsLeftInTurn));
        Assert.AreEqual((3, 2), (second.GridWidth, second.GridHeight));
        AssertCells([new(0, 1)], second.VisibleCells);
        Assert.AreEqual(GridObjectKind.Actor, second.VisibleCells[0].Objects.Single().Kind);
        var third = decisions.Observations[2];
        Assert.AreEqual((StepResult.Moved, new Position(0, 0)), (third.PreviousResult, third.Position));
        AssertCells([new(0, 0)], third.VisibleCells);
    }

    /// <summary>The first read of all comes after the end, from several threads at the same moment, and then once more.</summary>
    [TestMethod]
    public async Task FirstReadAfterTheEpisodeHasGoneOnHasTheCellsAndObjectsOfItsStep()
    {
        for (var round = 0; round < 100; round++)
        {
            var decisions = new ScriptedDecisionService(ActorAction.Down, ActorAction.Right, ActorAction.UpRight);
            await RunAsync(decisions, TextWorld.Parse("A#E/..."), radius: 5);
            var first = decisions.Observations[0];
            using var start = new Barrier(4);
            var readers = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(
                () =>
                {
                    start.SignalAndWait(TestContext.CancellationToken);
                    return Describe(first.VisibleCells);
                },
                TestContext.CancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)).ToArray();

            const string expected = "(0, 0):; (1, 0):; (2, 0):; (0, 1): Actor; (1, 1): Block";
            foreach (var read in await Task.WhenAll(readers))
            {
                Assert.AreEqual(expected, read);
            }

            Assert.AreEqual(expected, Describe(first.VisibleCells));
            Assert.AreEqual(
                "(0, 0): Actor; (1, 0):; (2, 0):; (0, 1):; (1, 1): Block; (2, 1): Exit",
                Describe(decisions.Observations[1].VisibleCells));
        }

        static string Describe(IReadOnlyList<VisibleCell> cells) => string.Join("; ", cells.Select(cell =>
            $"({cell.Position.X}, {cell.Position.Y}):{string.Concat(cell.Objects.Select(item => $" {item.Kind}"))}"));
    }

    /// <summary>A row of 12 cells: with the default of 5 the sixth cell to the right is the last one that is seen.</summary>
    [TestMethod]
    [DataRow(null, 6)]
    [DataRow(5, 6)]
    [DataRow(0, 1)]
    [DataRow(1, 2)]
    [DataRow(-1, 12)]
    [DataRow(100, 12)]
    public async Task RadiusLimitsWhatIsSeen(int? radius, int count)
    {
        var decisions = new ScriptedDecisionService(ActorAction.Stay);
        var setup = new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("A..........E"), MaxTurns = 1 };

        await Episodes.RunAsync(
            decisions,
            radius is { } value ? setup with { VisionRadius = value } : setup,
            new RecordingListener(),
            TestContext.CancellationToken);

        AssertCells(
            [.. Enumerable.Range(0, count).Select(x => new Position(x, 0))], decisions.Observations.Single().VisibleCells);
    }

    /// <summary>Spec 0015, AC-4: the largest radius does not reach to the end of the widest map, -1 does.</summary>
    [TestMethod]
    [DataRow(100, 101)]
    [DataRow(-1, 150)]
    public async Task LargestRadiusIsNotTheWholeOfTheWidestMap(int radius, int count)
    {
        var decisions = new ScriptedDecisionService(ActorAction.Stay);

        await RunAsync(decisions, TextWorld.Parse($"A{new string('.', 148)}E"), radius, maxTurns: 1);

        var observation = decisions.Observations.Single();
        Assert.AreEqual((150, 1), (observation.GridWidth, observation.GridHeight));
        AssertCells([.. Enumerable.Range(0, count).Select(x => new Position(x, 0))], observation.VisibleCells);
        Assert.AreEqual(
            radius == -1, observation.VisibleCells.Any(cell => cell.Objects.Any(item => item.Kind == GridObjectKind.Exit)));
    }

    [TestMethod]
    public async Task WholeMapHasAlsoTheCellsBehindBlocks()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Stay);

        await RunAsync(decisions, TextWorld.Parse("..#E/.#../A#.."), EpisodeLimits.WholeMapVision, maxTurns: 1);

        AssertCells(
            [.. Enumerable.Range(0, 12).Select(cell => new Position(cell % 4, cell / 4))],
            decisions.Observations.Single().VisibleCells);
    }

    private Task<EpisodeResult> RunAsync(
        ScriptedDecisionService decisions, WorldState state, int radius, int maxTurns = 200, RecordingListener? listener = null) =>
        Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = 1, InitialState = state, MaxTurns = maxTurns, VisionRadius = radius },
            listener ?? new RecordingListener(),
            TestContext.CancellationToken);

    /// <summary>Number, index and enumeration give the same cells, each once, and there is nothing behind the last one.</summary>
    /// <param name="expected">By Y and then by X.</param>
    private static void AssertCells(IReadOnlyList<Position> expected, IReadOnlyList<VisibleCell> cells, string name = "")
    {
        Assert.HasCount(expected.Count, cells, name);
        Assert.AreEqual(expected.Count, cells.Count, name);
        Assert.AreSequenceEqual(expected, cells.Select(cell => cell.Position), name);
        Assert.AreSequenceEqual(
            expected, Enumerable.Range(0, expected.Count).Select(index => cells[index].Position), name);
        foreach (var index in new[] { -1, expected.Count, int.MaxValue })
        {
            Assert.Throws<Exception>(() => cells[index], name);
        }
    }
}
