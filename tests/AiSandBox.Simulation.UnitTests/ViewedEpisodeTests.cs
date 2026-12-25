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

        static string? Describe(IReadOnlyList<CellRun>? visible) =>
            visible is null ? null : string.Join("; ", visible.Select(run => $"{run.Y}: {run.From}-{run.To}"));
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

    private static ViewedEpisode View(RecordingListener listener, int visionRadius = 5)
    {
        var viewed = new ViewedEpisode(listener.InitialStates.Single(), visionRadius);
        listener.Steps.ForEach(viewed.Append);
        return viewed;
    }

    /// <summary>The actor goes to and fro between two cells.</summary>
    private static ViewedEpisode Walk(int steps)
    {
        var viewed = new ViewedEpisode(TextWorld.Parse("A.E"), visionRadius: 5);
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
