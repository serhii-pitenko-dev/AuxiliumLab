using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Actions, steps, turns and the end of an episode. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class EpisodeRulesTests
{
    private const long Seed = -77;

    private readonly RecordingListener listener = new();

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(ActorAction.Up, StepResult.Moved, 2, 3)]
    [DataRow(ActorAction.Down, StepResult.Moved, 2, 1)]
    [DataRow(ActorAction.Left, StepResult.Moved, 1, 2)]
    [DataRow(ActorAction.Right, StepResult.Moved, 3, 2)]
    [DataRow(ActorAction.UpLeft, StepResult.Moved, 1, 3)]
    [DataRow(ActorAction.UpRight, StepResult.Moved, 3, 3)]
    [DataRow(ActorAction.DownLeft, StepResult.Moved, 1, 1)]
    [DataRow(ActorAction.DownRight, StepResult.Moved, 3, 1)]
    [DataRow(ActorAction.Stay, StepResult.Stayed, 2, 2)]
    public async Task ActionInFreeAreaChangesThePosition(ActorAction action, StepResult result, int x, int y)
    {
        // The actor is in (2, 2).
        var decisions = new ScriptedDecisionService(action, ActorAction.Stay, ActorAction.Stay);

        await RunAsync("....E/...../..A../...../.....", decisions, speed: 3, maxTurns: 2);

        var step = listener.Steps[0];
        Assert.AreEqual(action, step.Action);
        Assert.AreEqual(result, step.Result);
        ObjectMove[] changes = action == ActorAction.Stay ? [] : [new(1, new Position(x, y))];
        CollectionAssert.AreEqual(changes, step.Changes.ToArray());
        Assert.AreEqual(new Position(x, y), decisions.Observations[1].Position);

        // A move uses one step of the turn, a stay ends it.
        Assert.AreEqual(
            action == ActorAction.Stay ? (2, 3) : (1, 2),
            (listener.Steps[1].Turn, decisions.Observations[1].StepsLeftInTurn));
    }

    [TestMethod]
    [DataRow(ActorAction.Up, ".#./.A./..E", DisplayName = "Up into a block")]
    [DataRow(ActorAction.Down, "..E/.A./.#.", DisplayName = "Down into a block")]
    [DataRow(ActorAction.Left, "..E/#A./...", DisplayName = "Left into a block")]
    [DataRow(ActorAction.Right, "..E/.A#/...", DisplayName = "Right into a block")]
    [DataRow(ActorAction.UpLeft, "#../.A./..E", DisplayName = "Up-left into a block")]
    [DataRow(ActorAction.UpRight, "..#/.A./..E", DisplayName = "Up-right into a block")]
    [DataRow(ActorAction.DownLeft, "..E/.A./#..", DisplayName = "Down-left into a block")]
    [DataRow(ActorAction.DownRight, "..E/.A./..#", DisplayName = "Down-right into a block")]
    [DataRow(ActorAction.Up, ".A./.../..E", DisplayName = "Up over the edge")]
    [DataRow(ActorAction.Down, "..E/.../.A.", DisplayName = "Down over the edge")]
    [DataRow(ActorAction.Left, "..E/A../...", DisplayName = "Left over the edge")]
    [DataRow(ActorAction.Right, "E../..A/...", DisplayName = "Right over the edge")]
    [DataRow(ActorAction.UpLeft, ".A./.../..E", DisplayName = "Up-left over the upper edge")]
    [DataRow(ActorAction.UpLeft, "..E/A../...", DisplayName = "Up-left over the left edge")]
    [DataRow(ActorAction.UpLeft, "A../.../..E", DisplayName = "Up-left in the corner")]
    [DataRow(ActorAction.UpRight, ".A./.../..E", DisplayName = "Up-right over the upper edge")]
    [DataRow(ActorAction.UpRight, "E../..A/...", DisplayName = "Up-right over the right edge")]
    [DataRow(ActorAction.UpRight, "..A/.../E..", DisplayName = "Up-right in the corner")]
    [DataRow(ActorAction.DownLeft, "..E/.../.A.", DisplayName = "Down-left over the lower edge")]
    [DataRow(ActorAction.DownLeft, "..E/A../...", DisplayName = "Down-left over the left edge")]
    [DataRow(ActorAction.DownLeft, "..E/.../A..", DisplayName = "Down-left in the corner")]
    [DataRow(ActorAction.DownRight, "E../.../.A.", DisplayName = "Down-right over the lower edge")]
    [DataRow(ActorAction.DownRight, "E../..A/...", DisplayName = "Down-right over the right edge")]
    [DataRow(ActorAction.DownRight, "E../.../..A", DisplayName = "Down-right in the corner")]
    public async Task MoveIntoBlockOrEdgeLeavesTheActorAndUsesAStep(ActorAction action, string world)
    {
        var decisions = new ScriptedDecisionService(action, ActorAction.Stay);

        var result = await RunAsync(world, decisions, speed: 3, maxTurns: 1);

        Assert.AreEqual(StepResult.Blocked, listener.Steps[0].Result);
        Assert.IsEmpty(listener.Steps[0].Changes);
        Assert.AreEqual(1, result.BlockedSteps);
        var (before, after) = (decisions.Observations[0], decisions.Observations[1]);
        Assert.AreEqual(before.Position, after.Position);
        Assert.AreEqual(world, TextWorld.Draw(after));
        Assert.AreEqual((3, 2), (before.StepsLeftInTurn, after.StepsLeftInTurn));
        Assert.AreEqual(StepResult.Blocked, after.PreviousResult);
    }

    /// <summary>Only the target cell decides: none, each one and both of the cells beside the diagonal are taken.</summary>
    [TestMethod]
    [DataRow(ActorAction.UpLeft, -1, 1)]
    [DataRow(ActorAction.UpRight, 1, 1)]
    [DataRow(ActorAction.DownLeft, -1, -1)]
    [DataRow(ActorAction.DownRight, 1, -1)]
    public async Task DiagonalMoveDoesNotLookAtTheCellsBesideIt(ActorAction action, int x, int y)
    {
        // The actor is in (2, 2).
        var free = TextWorld.Parse("..E../...../..A../...../.....");
        var (first, second) = (new Position(2 + x, 2), new Position(2, 2 + y));
        foreach (var taken in new Position[][] { [], [first], [second], [first, second] })
        {
            var blocks = taken.Select((cell, index) => new GridObjectState(GridObjectKind.Block, 3 + index, cell));
            var decisions = new ScriptedDecisionService(action, ActorAction.Stay);
            var steps = new RecordingListener();

            await Episodes.RunAsync(
                decisions,
                new EpisodeSetup
                {
                    Seed = Seed, InitialState = free with { Objects = [.. free.Objects, .. blocks] }, ActorSpeed = 3, MaxTurns = 1,
                },
                steps,
                TestContext.CancellationToken);

            var name = $"Taken: {string.Join(", ", taken)}";
            Assert.AreEqual($"1 1 actor 1 {action} Moved 1 to ({2 + x}, {2 + y})", TextWorld.Describe(steps.Steps[0]), name);
            Assert.AreEqual(
                (new Position(2 + x, 2 + y), 2), (decisions.Observations[1].Position, decisions.Observations[1].StepsLeftInTurn), name);
        }
    }

    [TestMethod]
    public async Task TurnHasAsManyStepsAsTheSpeed()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Right, ActorAction.Up);

        var result = await RunAsync("E.../..../A...", decisions, speed: 3, maxTurns: 1);

        string[] expected =
        [
            "1 1 actor 1 Right Moved 1 to (1, 0)", "2 1 actor 1 Right Moved 1 to (2, 0)", "3 1 actor 1 Up Moved 1 to (2, 1)",
        ];
        AssertSteps(expected);
        AssertStepsLeft(decisions, 3, 2, 1);
        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.TurnLimitReached, 1, 3, 0, Seed, 2), result);
    }

    [TestMethod]
    public async Task WithSpeedOneEveryStepIsATurn()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Down, ActorAction.Stay, ActorAction.Up);

        var result = await RunAsync("E.../..../A...", decisions, speed: 1, maxTurns: 4);

        string[] expected =
        [
            "1 1 actor 1 Right Moved 1 to (1, 0)", "2 2 actor 1 Down Blocked", "3 3 actor 1 Stay Stayed",
            "4 4 actor 1 Up Moved 1 to (1, 1)",
        ];
        AssertSteps(expected);
        AssertStepsLeft(decisions, 1, 1, 1, 1);
        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.TurnLimitReached, 4, 4, 1, Seed, 2), result);
    }

    [TestMethod]
    public async Task StayEndsTheTurnAndItsUnusedStepsAreNotCounted()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Stay, ActorAction.Stay);

        var result = await RunAsync("..E/A#.", decisions, speed: 3, maxTurns: 2);

        AssertSteps(["1 1 actor 1 Right Blocked", "2 1 actor 1 Stay Stayed", "3 2 actor 1 Stay Stayed"]);
        AssertStepsLeft(decisions, 3, 2, 3);
        StepResult?[] previousResults = [null, StepResult.Blocked, StepResult.Stayed];
        CollectionAssert.AreEqual(
            previousResults, decisions.Observations.Select(observation => observation.PreviousResult).ToArray());
        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.TurnLimitReached, 2, 3, 1, Seed, 2), result);
    }

    [TestMethod]
    [DataRow(3, 200, DisplayName = "In the middle of a turn")]
    [DataRow(3, 1, DisplayName = "In the middle of the last turn")]
    [DataRow(2, 1, DisplayName = "In the last step of the last turn")]
    public async Task EnteringTheExitEndsTheEpisodeAtOnce(int speed, int maxTurns)
    {
        // A third decision would fail: there are only two.
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Right);

        var result = await RunAsync("A.E.", decisions, speed, maxTurns);

        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.ExitReached, 1, 2, 0, Seed, 2), result);
        AssertSteps(["1 1 actor 1 Right Moved 1 to (1, 0)", "2 1 actor 1 Right Moved 1 to (2, 0)"]);
    }

    [TestMethod]
    [DataRow("..E/A..", ActorAction.DownLeft, DisplayName = "First blocked by the edge")]
    [DataRow(".#E/A..", ActorAction.UpRight, DisplayName = "First blocked by a block")]
    public async Task DiagonalMoveIntoTheExitEndsTheEpisodeAtOnce(string world, ActorAction blocked)
    {
        // The fourth decision is never asked for.
        var decisions = new ScriptedDecisionService(blocked, ActorAction.Right, ActorAction.UpRight, ActorAction.Stay);

        var result = await RunAsync(world, decisions, speed: 2, maxTurns: 200);

        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.ExitReached, 2, 3, 1, Seed, 2), result);
        AssertSteps(
        [
            $"1 1 actor 1 {blocked} Blocked", "2 1 actor 1 Right Moved 1 to (1, 0)", "3 2 actor 1 UpRight Moved 1 to (2, 1)",
        ]);
        Assert.HasCount(3, decisions.Observations);
    }

    private Task<EpisodeResult> RunAsync(string world, IDecisionService decisions, int speed, int maxTurns) =>
        Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = Seed, InitialState = TextWorld.Parse(world), ActorSpeed = speed, MaxTurns = maxTurns },
            listener,
            TestContext.CancellationToken);

    private void AssertSteps(string[] expected) =>
        CollectionAssert.AreEqual(expected, listener.Steps.Select(TextWorld.Describe).ToArray());

    private static void AssertStepsLeft(ScriptedDecisionService decisions, params int[] expected) =>
        CollectionAssert.AreEqual(
            expected, decisions.Observations.Select(observation => observation.StepsLeftInTurn).ToArray());
}
