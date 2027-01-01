using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Steps for viewing: old positions, pieces, the state after a step, and reading while steps are added.</summary>
[TestClass]
public sealed class ViewedEpisodeTests
{
    private static readonly ActorId Actor = new(1);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task StepHasTheCellOfTheActorAndTheOldPositions()
    {
        var listener = new RecordingListener();
        await Episodes.RunAsync(
            new ScriptedDecisionService(
                ActorAction.Up, ActorAction.Left, ActorAction.Stay, ActorAction.Right, ActorAction.Right),
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("..E/A#."), ActorSpeed = 3 },
            listener,
            TestContext.CancellationToken);
        var viewed = View(listener);

        var page = viewed.GetSteps(1, 100);

        Assert.AreEqual(5, page.Total);
        Assert.AreSequenceEqual(
            [
                "1 1 (0, 0) Up Moved: 1 (0, 0) (0, 1)",
                "2 1 (0, 1) Left Blocked:",
                "3 1 (0, 1) Stay Stayed:",
                "4 2 (0, 1) Right Moved: 1 (0, 1) (1, 1)",
                "5 2 (1, 1) Right Moved: 1 (1, 1) (2, 1)",
            ],
            page.Items.Select(Describe));
    }

    /// <summary>At first the block hides the exit, which is seen from the lower row.</summary>
    [TestMethod]
    [DataRow(5, "0: 0-2; 1: 0-1", "0: 0-2; 1: 0-2", "0: 0-2; 1: 0-2")]
    [DataRow(1, "0: 0-0; 1: 0-1", "0: 0-1; 1: 0-0", "0: 0-2; 1: 1-1")]
    [DataRow(0, "1: 0-0", "0: 0-0", "0: 1-1")]
    [DataRow(-1, null, null, null)]
    public async Task StepsAndStatesHaveWhatTheActorSeesAfterThem(int radius, params string?[] expected)
    {
        var listener = new RecordingListener();
        await Episodes.RunAsync(
            new ScriptedDecisionService(ActorAction.Down, ActorAction.Down, ActorAction.Right, ActorAction.UpRight),
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("A#E/..."), VisionRadius = radius },
            listener,
            TestContext.CancellationToken);
        var viewed = View(listener, radius);

        // The second step is blocked: the actor sees the same after it.
        string?[] afterEachStep = [expected[0], expected[1], expected[1], expected[2]];
        for (var step = 0; step < afterEachStep.Length; step++)
        {
            Assert.AreEqual(afterEachStep[step], Describe(viewed.FindStateAfter(step)!.Visible), $"State {step}");
        }

        Assert.AreSequenceEqual(afterEachStep[1..], viewed.GetSteps(1, 3).Items.Select(step => Describe(step.Visible)));
    }

    [TestMethod]
    public async Task StateAfterAStepIsTheOneOfTheRecording()
    {
        var listener = new RecordingListener();
        var random = new Random(5);
        var actions = Enumerable.Range(0, 300).Select(_ => (ActorAction)random.Next(1, 10)).ToArray();
        var setup = new EpisodeSetup { Seed = 3, Map = new MapSettings { Width = 30, Height = 30 }, MaxTurns = 30, ActorSpeed = 10 };
        await Episodes.RunAsync(
            new ScriptedDecisionService(actions), setup, listener, TestContext.CancellationToken);
        var viewed = View(listener);
        var recorded = new RecordedEpisode(listener.InitialStates.Single(), listener.Steps);
        Assert.IsGreaterThan(100, listener.Steps.Count);

        for (var step = 0; step <= listener.Steps.Count; step++)
        {
            Assert.AreEqual(
                TextWorld.Describe(recorded.GetStateAfter(step)), TextWorld.Describe(viewed.FindStateAfter(step)!.State));
        }

        Assert.IsNull(viewed.FindStateAfter(listener.Steps.Count + 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => viewed.FindStateAfter(-1));
    }

    [TestMethod]
    [DataRow(1, 1, 1, 1)]
    [DataRow(1, 100, 1, 100)]
    [DataRow(101, 100, 101, 50)]
    [DataRow(150, 1, 150, 1)]
    [DataRow(151, 100, 0, 0, DisplayName = "Behind the last one")]
    [DataRow(int.MaxValue, int.MaxValue, 0, 0)]
    [DataRow(2, int.MaxValue, 2, 149)]
    public void OnlyExistingStepsAreGiven(int from, int take, int first, int count)
    {
        var page = Walk(150).GetSteps(from, take);

        Assert.AreEqual(150, page.Total);
        Assert.AreSequenceEqual(Enumerable.Range(first, count), page.Items.Select(step => step.Number));
    }

    [TestMethod]
    public void EpisodeWithoutStepsHasItsInitialState()
    {
        var viewed = Walk(0);

        Assert.AreEqual((0, 0), (viewed.Total, viewed.GetSteps(1, 100).Items.Count));
        Assert.AreEqual(TextWorld.Describe(viewed.InitialState), TextWorld.Describe(viewed.FindStateAfter(0)!.State));
        Assert.IsNull(viewed.FindStateAfter(1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => viewed.GetSteps(0, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => viewed.GetSteps(1, 0));
    }

    [TestMethod]
    [DataRow(2)]
    [DataRow(4)]
    public void StepThatDoesNotFollowIsRefused(int number)
    {
        var viewed = Walk(2);

        Assert.ThrowsExactly<InvalidOperationException>(() => viewed.Append(Step(number)));
        Assert.AreEqual(2, viewed.Total);
    }

    [TestMethod]
    public async Task ReadersSeeOnlyCompleteStepsWhileOthersAreAdded()
    {
        const int count = 30_000;
        var viewed = Walk(0);
        using var start = new Barrier(5);
        var readers = Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            start.SignalAndWait();
            var seen = 0;
            while (seen < count)
            {
                var page = viewed.GetSteps(seen + 1, 100);
                foreach (var step in page.Items)
                {
                    Assert.AreEqual(++seen, step.Number);
                    Assert.AreEqual(CellAfter(seen - 1), step.ActorPosition);
                }

                Assert.IsGreaterThanOrEqualTo(seen, page.Total);
                Assert.AreEqual(CellAfter(seen), viewed.FindStateAfter(seen)!.State.Objects[0].Position);
                Assert.IsGreaterThanOrEqualTo(page.Total, viewed.Total);
            }
        })).ToArray();

        start.SignalAndWait(TestContext.CancellationToken);
        for (var number = 1; number <= count; number++)
        {
            viewed.Append(Step(number));
        }

        await Task.WhenAll(readers).WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(5)]
    public async Task ExploredCellsAreTheUnionOfTheVisibleOnesWhateverIsReadFirst(int radius)
    {
        var listener = await WanderAsync(radius);
        var count = listener.Steps.Count;
        var (explored, newlySeen) = Unite(View(listener, radius));

        // Every reader begins with another part of an episode that nobody has read.
        var last = View(listener, radius);
        Assert.AreEqual(0, last.Explored!.CalculatedViews);
        for (var step = count; step >= 0; step--)
        {
            Assert.AreEqual(explored[step], Describe(last.FindStateAfter(step)!.Explored), $"State {step}");
        }

        var middle = View(listener, radius).GetSteps(41, 30).Items;
        Assert.AreSequenceEqual(newlySeen[41..71], middle.Select(step => Describe(step.NewlySeen)));
        var all = View(listener, radius);
        Assert.AreSequenceEqual(newlySeen[1..], all.GetSteps(1, count).Items.Select(step => Describe(step.NewlySeen)));

        var cells = listener.Steps.SelectMany(step => step.Changes).Select(change => change.Position)
            .Append(listener.InitialStates.Single().Objects.Single(item => item.Kind == GridObjectKind.Actor).Position)
            .Distinct()
            .Count();
        Assert.AreEqual(cells, last.Explored.CalculatedViews);
        Assert.AreEqual(cells, all.Explored!.CalculatedViews);
    }

    [TestMethod]
    public async Task BlockedAndStayingActorsSeeNothingNew()
    {
        var listener = new RecordingListener();
        await Episodes.RunAsync(
            new ScriptedDecisionService(ActorAction.Up, ActorAction.Down, ActorAction.Stay, ActorAction.Left, ActorAction.Right),
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("....E/.A.../.#..."), VisionRadius = 1, MaxTurns = 5, ActorSpeed = 1 },
            listener,
            TestContext.CancellationToken);
        var viewed = View(listener, visionRadius: 1);

        Assert.AreEqual("0: 1-1; 1: 0-2; 2: 1-1", Describe(viewed.FindStateAfter(0)!.Explored));
        Assert.AreSequenceEqual(
            ["2: 0-0; 2: 2-2", "", "", "0: 0-0", ""], viewed.GetSteps(1, 5).Items.Select(step => Describe(step.NewlySeen)));
        Assert.AreEqual("0: 0-1; 1: 0-2; 2: 0-2", Describe(viewed.FindStateAfter(5)!.Explored));
    }

    /// <summary>Null means only that there is no limit, not that everything is seen by chance.</summary>
    [TestMethod]
    public void WholeMapWithinTheRadiusIsStillAList()
    {
        var viewed = new ViewedEpisode(TextWorld.Parse(".AE"), visionRadius: 1, enemyVisionRadius: 5, BrainKind.Random, BrainKind.Random);
        Assert.AreEqual("0: 0-2", Describe(viewed.FindStateAfter(0)!.Explored));

        var unlimited = new ViewedEpisode(TextWorld.Parse("A.E"), EpisodeLimits.WholeMapVision, enemyVisionRadius: 5, BrainKind.Random, BrainKind.Random);
        unlimited.Append(Step(1));
        Assert.IsNull(unlimited.Explored);
        Assert.IsNull(unlimited.FindStateAfter(1)!.Explored);
        Assert.IsNull(unlimited.GetSteps(1, 1).Items.Single().NewlySeen);
    }

    [TestMethod]
    public async Task ReadersGetTheExploredCellsOfTheirStepWhileOthersAreAdded()
    {
        const int radius = 3;
        var listener = await WanderAsync(radius);
        var (explored, newlySeen) = Unite(View(listener, radius));
        for (var round = 0; round < 20; round++)
        {
            var viewed = new ViewedEpisode(listener.InitialStates.Single(), radius, enemyVisionRadius: 5, BrainKind.Random, BrainKind.Random);
            using var start = new Barrier(5);
            var readers = Enumerable.Range(0, 4).Select(reader => Task.Run(() =>
            {
                var random = new Random((round * 10) + reader);
                start.SignalAndWait();
                int total;
                do
                {
                    total = viewed.Total;
                    var step = random.Next(total + 1);
                    Assert.AreEqual(explored[step], Describe(viewed.FindStateAfter(step)!.Explored));
                    foreach (var item in viewed.GetSteps(step + 1, 20).Items)
                    {
                        Assert.AreEqual(newlySeen[item.Number], Describe(item.NewlySeen));
                    }
                }
                while (total < listener.Steps.Count);
            })).ToArray();

            start.SignalAndWait(TestContext.CancellationToken);
            foreach (var step in listener.Steps)
            {
                viewed.Append(step);
                Thread.SpinWait(200);
            }

            await Task.WhenAll(readers).WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);
        }
    }

    /// <summary>At random on a map with blocks, with blocked steps, stays and ways back.</summary>
    private async Task<RecordingListener> WanderAsync(int radius)
    {
        var listener = new RecordingListener();
        var random = new Random(8);
        var setup = new EpisodeSetup
        {
            Seed = 3,
            Map = new MapSettings { Width = 30, Height = 30 },
            MaxTurns = 30,
            ActorSpeed = 10,
            VisionRadius = radius,
        };
        await Episodes.RunAsync(
            new ScriptedDecisionService([.. Enumerable.Range(0, 300).Select(_ => (ActorAction)random.Next(1, 10))]),
            setup,
            listener,
            TestContext.CancellationToken);
        Assert.IsGreaterThan(100, listener.Steps.Count);
        return listener;
    }

    /// <summary>By step from 0 on, calculated only from the visible cells.</summary>
    private static (string?[] Explored, string?[] NewlySeen) Unite(ViewedEpisode viewed)
    {
        var width = viewed.InitialState.Width;
        var seen = new SortedSet<(int Y, int X)>();
        var (explored, newlySeen) = (new List<string?>(), new List<string?>());
        for (var step = 0; step <= viewed.Total; step++)
        {
            var visible = viewed.FindStateAfter(step)!.Visible!
                .SelectMany(run => Enumerable.Range(run.From, run.To - run.From + 1).Select(x => (run.Y, x)));
            var added = new SortedSet<(int Y, int X)>(visible.Where(seen.Add));
            newlySeen.Add(DescribeCells(added));
            explored.Add(DescribeCells(seen));
        }

        return ([.. explored], [.. newlySeen]);

        string DescribeCells(SortedSet<(int Y, int X)> cells) => string.Join("; ", cells
            .Where(cell => !cells.Contains((cell.Y, cell.X - 1)))
            .Select(cell => $"{cell.Y}: {cell.X}-{Enumerable.Range(cell.X, width).First(x => !cells.Contains((cell.Y, x + 1)))}"));
    }

    private static string? Describe(IReadOnlyList<CellRun>? cells) =>
        cells is null ? null : string.Join("; ", cells.Select(run => $"{run.Y}: {run.From}-{run.To}"));

    private static ViewedEpisode View(RecordingListener listener, int visionRadius = 5)
    {
        var viewed = new ViewedEpisode(listener.InitialStates.Single(), visionRadius, enemyVisionRadius: 5, BrainKind.Random, BrainKind.Random);
        listener.Steps.ForEach(viewed.Append);
        return viewed;
    }

    /// <summary>The actor goes to and fro between two cells.</summary>
    private static ViewedEpisode Walk(int steps)
    {
        var viewed = new ViewedEpisode(TextWorld.Parse("A.E"), visionRadius: 5, enemyVisionRadius: 5, BrainKind.Random, BrainKind.Random);
        for (var number = 1; number <= steps; number++)
        {
            viewed.Append(Step(number));
        }

        return viewed;
    }

    private static Position CellAfter(int step) => new(step % 2, 0);

    private static EpisodeStep Step(int number) => new(
        number,
        Turn: number,
        Actor,
        number % 2 == 1 ? ActorAction.Right : ActorAction.Left,
        StepResult.Moved,
        [new ObjectMove(Actor.Value, CellAfter(number))]);

    private static string Describe(ViewedStep step) => string.Join(' ',
    [
        $"{step.Number} {step.Turn} {Describe(step.ActorPosition)} {step.Action} {step.Result}:",
        .. step.Changes.Select(change => $"{change.ObjectId} {Describe(change.From)} {Describe(change.To)}"),
    ]);

    private static string Describe(Position position) => $"({position.X}, {position.Y})";
}
