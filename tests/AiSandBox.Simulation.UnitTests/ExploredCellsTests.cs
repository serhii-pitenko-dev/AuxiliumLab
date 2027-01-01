using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// AC-7 of spec 0010. What is expected uses nothing of the engine: the way of the actor is written by hand, what it sees from
/// a cell comes from <see cref="LinesOfSight"/>, and the union is made here.
/// </summary>
[TestClass]
public sealed class ExploredCellsTests
{
    /// <summary>The top row is y = 4, the actor begins in (1, 2).</summary>
    private const string World = "......./.##..#./.A..#.E/..#..../.......";

    /// <summary>A blocked step at both ends, a stay, and a way there and back.</summary>
    private static readonly ActorAction[] Script =
    [
        ActorAction.Up, ActorAction.Right, ActorAction.Right, ActorAction.Stay, ActorAction.Up, ActorAction.Up,
        ActorAction.Down, ActorAction.Down, ActorAction.Left, ActorAction.Left, ActorAction.Down, ActorAction.Down,
        ActorAction.Right, ActorAction.Down, ActorAction.Stay,
    ];

    /// <summary>The cell of the actor in the initial state and after every step of <see cref="Script"/>.</summary>
    private static readonly Position[] Way =
    [
        new(1, 2), new(1, 2), new(2, 2), new(3, 2), new(3, 2), new(3, 3), new(3, 4), new(3, 3), new(3, 2), new(2, 2),
        new(1, 2), new(1, 1), new(1, 0), new(2, 0), new(2, 0), new(2, 0),
    ];

    /// <summary>The different cells of <see cref="Way"/>, counted by hand.</summary>
    private const int CellsOfTheWay = 8;

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(5)]
    public async Task EveryFirstReadOfAHandWrittenEpisodeGivesTheUnion(int radius)
    {
        var listener = await PlayAsync();
        var (explored, newlySeen) = Unite(listener.InitialStates.Single(), Way, radius);

        for (var step = 0; step <= Script.Length; step++)
        {
            Assert.AreEqual(explored[step], Describe(View(listener, radius).FindStateAfter(step)!.Explored), $"State {step}");
        }

        for (var from = 1; from <= Script.Length; from++)
        {
            for (var take = 1; take <= Script.Length + 1 - from; take++)
            {
                Assert.AreSequenceEqual(
                    newlySeen[from..(from + take)],
                    View(listener, radius).GetSteps(from, take).Items.Select(step => Describe(step.NewlySeen)),
                    $"Steps {from}, {take}");
            }
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(5)]
    public async Task ViewsAreCalculatedOnceForEveryCellAndOnlyForAReader(int radius)
    {
        var viewed = View(await PlayAsync(), radius);
        Assert.AreEqual(Script.Length, viewed.Total);
        Assert.AreEqual(0, viewed.Explored!.CalculatedViews);

        viewed.FindStateAfter(3);
        Assert.AreEqual(3, viewed.Explored.CalculatedViews);
        for (var step = Script.Length; step >= 0; step--)
        {
            viewed.FindStateAfter(step);
            viewed.GetSteps(step + 1, 100);
        }

        Assert.AreEqual(CellsOfTheWay, viewed.Explored.CalculatedViews);
    }

    [TestMethod]
    public async Task WholeMapVisionHasNoExploredCells()
    {
        var viewed = View(await PlayAsync(), EpisodeLimits.WholeMapVision);

        Assert.IsTrue(Enumerable.Range(0, Script.Length + 1).All(step => viewed.FindStateAfter(step)!.Explored is null));
        Assert.IsTrue(viewed.GetSteps(1, 100).Items.All(step => step.NewlySeen is null));
    }

    /// <summary>From its middle cell a radius of 1 covers the whole map: still a list, and later steps have an empty one.</summary>
    [TestMethod]
    public async Task OpenMapThatIsSeenAsAWholeHasLists()
    {
        var listener = new RecordingListener();
        await Episodes.RunAsync(
            new ScriptedDecisionService(ActorAction.Right, ActorAction.Stay, ActorAction.Left),
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("A.E"), VisionRadius = 1, ActorSpeed = 1, MaxTurns = 3 },
            listener,
            TestContext.CancellationToken);
        var viewed = View(listener, visionRadius: 1);

        Assert.AreEqual("0: 0-1", Describe(viewed.FindStateAfter(0)!.Explored));
        Assert.AreEqual("0: 0-2", Describe(viewed.FindStateAfter(1)!.Explored));
        Assert.AreEqual("0: 0-2", Describe(viewed.FindStateAfter(3)!.Explored));
        Assert.AreSequenceEqual(["0: 2-2", "", ""], viewed.GetSteps(1, 3).Items.Select(step => Describe(step.NewlySeen)));
    }

    /// <summary>The live run of the product, with readers that begin at different steps while it is played.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(5)]
    public async Task ReadersOfALiveRunThatGoesOnGetTheUnionOfTheirStep(int radius)
    {
        const long seed = 42;
        await using var host = new SeriesTestHost();
        var random = new Random(8);
        // The live run waits once, so that it cannot end before all readers have begun.
        using var haveBegun = new CountdownEvent(4);
        host.Brain.Plays = (_, step) =>
        {
            Assert.IsTrue(step != 100 || haveBegun.Wait(StateWatch.HangLimit));
            Thread.SpinWait(5_000);
            return (ActorAction)random.Next(1, 10);
        };
        var id = host.StartLiveRun(
            new LiveRunSettings
            {
                Map = new MapSettings { Width = 25, Height = 20 }, MaxTurns = 150, ActorSpeed = 10, VisionRadius = radius,
            },
            seed);
        await host.Watch.UntilAsync(() => host.GetLiveRun(id).Steps > 0, "the live run plays");

        // Threads of their own: in a busy test run the pool can give them none for longer than the live run waits.
        var readers = Enumerable.Range(0, 4).Select(number => Task.Factory.StartNew(() =>
        {
            var own = new Random(number);
            var states = new List<(int Step, string? Cells)>();
            var steps = new List<(int Step, string? Cells)>();
            var reads = 0;
            while (host.GetLiveRun(id) is { State: LiveRunState.Running } run)
            {
                var step = own.Next(run.Steps + 1);
                states.Add((step, Describe(host.GetLiveRunState(id, step).Explored)));
                steps.AddRange(host.GetLiveRunSteps(id, step + 1, 20).Items.Select(item => (item.Number, Describe(item.NewlySeen))));
                if (++reads == 3)
                {
                    haveBegun.Signal();
                }
            }

            return (States: states, Steps: steps);
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        var answers = await Task.WhenAll(readers).WaitAsync(StateWatch.HangLimit, TestContext.CancellationToken);

        var total = (await host.UntilLiveRunEndedAsync(id)).Steps;
        Assert.IsGreaterThan(100, total);
        var way = Enumerable.Range(0, total + 1)
            .Select(step => host.GetLiveRunState(id, step).State.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position)
            .ToArray();
        var (explored, newlySeen) = Unite(host.GetLiveRunState(id, 0).State, way, radius);
        foreach (var (step, cells) in answers.SelectMany(answer => answer.States))
        {
            Assert.AreEqual(explored[step], cells, $"State {step}");
        }

        foreach (var (step, cells) in answers.SelectMany(answer => answer.Steps))
        {
            Assert.AreEqual(newlySeen[step], cells, $"Step {step}");
        }

        Assert.AreEqual(way.Distinct().Count(), host.FindLiveRunEpisode(id)!.Explored!.CalculatedViews);
    }

    /// <summary>Whoever asks only how far the live run is reads no cells.</summary>
    [TestMethod]
    public async Task LiveRunWithoutAReaderCalculatesNothing()
    {
        await using var host = new SeriesTestHost();
        host.Brain.Plays = (_, step) => step % 2 == 1 ? ActorAction.Up : ActorAction.Down;
        var id = host.StartLiveRun(
            new LiveRunSettings { Map = new MapSettings { Width = 20, Height = 20 }, MaxTurns = 10, ActorSpeed = 3 }, 42);

        Assert.IsGreaterThan(5, (await host.UntilLiveRunEndedAsync(id)).Steps);

        Assert.AreEqual(0, host.FindLiveRunEpisode(id)!.Explored!.CalculatedViews);
    }

    /// <summary>
    /// The recorded actor goes from the left to the exit on the right, and the new episode begins in its third cell. The cells
    /// are found by hand: with the radius 1 the actor sees its own cell and the four beside it.
    /// </summary>
    [TestMethod]
    public async Task EpisodeFromAStepOfARecordingBeginsWithoutTheCellsOfBefore()
    {
        await using var host = new SeriesTestHost();
        host.Brain.Acts = _ => ActorAction.Right;
        await host.StartReadyWorkerAsync();
        var command = new StartSeriesCommand(
            new SeriesSettings { Episodes = 1, Map = null, MaxTurns = 4, ActorSpeed = 2, VisionRadius = 1 },
            Seed: 42,
            Threads: null,
            new RecordingSettings());
        var source = await host.StartAsync(command with { Map = TextWorld.Parse("A...E/#....") });
        await host.Store.UntilStateAsync(source, SeriesState.Completed);
        Assert.AreEqual("0: 0-2; 1: 0-3", Describe((await host.GetRecordingStateAsync(source, 1, 2)).Explored));

        var id = await host.StartAsync(command with { Seed = 43, StartFrom = new RecordingStep(source, 1, 2) });
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        Assert.AreEqual("0: 2-2; 1: 1-3", Describe((await host.GetRecordingStateAsync(id, 1, 0)).Explored));
        Assert.AreSequenceEqual(
            ["0: 3-3; 1: 4-4", "0: 4-4"],
            (await host.GetRecordingStepsAsync(id, 1)).Items.Select(step => Describe(step.NewlySeen)));
        Assert.AreEqual("0: 2-4; 1: 1-4", Describe((await host.GetRecordingStateAsync(id, 1, 2)).Explored));
    }

    private async Task<RecordingListener> PlayAsync()
    {
        var listener = new RecordingListener();
        await Episodes.RunAsync(
            new ScriptedDecisionService(Script),
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse(World), ActorSpeed = 3, MaxTurns = 6 },
            listener,
            TestContext.CancellationToken);
        Assert.HasCount(Script.Length, listener.Steps);
        Assert.AreSequenceEqual(
            [1, 14], listener.Steps.Where(step => step.Result == StepResult.Blocked).Select(step => step.Number));
        return listener;
    }

    private static ViewedEpisode View(RecordingListener listener, int visionRadius)
    {
        var viewed = new ViewedEpisode(listener.InitialStates.Single(), visionRadius, enemyVisionRadius: 5, BrainKind.Random, BrainKind.Random);
        listener.Steps.ForEach(viewed.Append);
        return viewed;
    }

    /// <summary>By step from 0 on.</summary>
    /// <param name="way">The cell of the actor in the initial state and after every step.</param>
    private static (string[] Explored, string[] NewlySeen) Unite(WorldState world, Position[] way, int radius)
    {
        var lines = new LinesOfSight(
            world.Width,
            world.Height,
            world.Objects.Where(item => item.Kind == GridObjectKind.Block).Select(item => item.Position).ToHashSet());
        var views = way.Distinct().ToDictionary(cell => cell, cell => lines.FindVisible(cell)
            .Where(seen => Square(seen.X - cell.X) + Square(seen.Y - cell.Y) <= Square(radius))
            .ToHashSet());
        var union = new HashSet<Position>();
        var (explored, newlySeen) = (new List<string>(), new List<string>());
        foreach (var cell in way)
        {
            HashSet<Position> added = [.. views[cell].Except(union)];
            union.UnionWith(added);
            newlySeen.Add(DescribeCells(added));
            explored.Add(DescribeCells(union));
        }

        return ([.. explored], [.. newlySeen]);

        static int Square(int value) => value * value;
    }

    private static string DescribeCells(HashSet<Position> cells) => string.Join("; ",
        from cell in cells
        where !cells.Contains(new Position(cell.X - 1, cell.Y))
        orderby cell.Y, cell.X
        select $"{cell.Y}: {cell.X}-{Enumerable.Range(cell.X, 101).First(x => !cells.Contains(new Position(x + 1, cell.Y)))}");

    private static string? Describe(IReadOnlyList<CellRun>? cells) =>
        cells is null ? null : string.Join("; ", cells.Select(run => $"{run.Y}: {run.From}-{run.To}"));
}
