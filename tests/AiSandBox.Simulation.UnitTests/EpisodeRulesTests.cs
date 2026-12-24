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
        var decisions = new ScriptedDecisionService(action, ActorAction.Stay);

        await RunAsync("....E/...../..A../...../.....", decisions, speed: 1, maxTurns: 2);

        var step = listener.Steps[0];
        Assert.AreEqual(action, step.Action);
        Assert.AreEqual(result, step.Result);
        ObjectMove[] changes = action == ActorAction.Stay ? [] : [new(1, new Position(x, y))];
        CollectionAssert.AreEqual(changes, step.Changes.ToArray());
        Assert.AreEqual(new Position(x, y), decisions.Observations[1].Position);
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
