using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace AiSandBox.Simulation.UnitTests;

[TestClass]
public sealed class EpisodeRunnerTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task ReadyWorldIsPlayedToTheExit()
    {
        // . . E
        // A # .
        var world = new WorldState(3, 2,
        [
            new(GridObjectKind.Actor, 1, new Position(0, 0)),
            new(GridObjectKind.Exit, 2, new Position(2, 1)),
            new(GridObjectKind.Block, 3, new Position(1, 0)),
        ]);
        var decisions = new ScriptedDecisionService(
            ActorAction.Right, ActorAction.Up, ActorAction.Stay, ActorAction.Right, ActorAction.Right);
        var listener = new RecordingListener();
        var runner = new EpisodeRunner(decisions, NullLogger<EpisodeRunner>.Instance);

        var result = await runner.RunAsync(
            new EpisodeSetup { Seed = 7, InitialState = world },
            listener,
            TestContext.CancellationToken);

        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.ExitReached, Turns: 2, Steps: 5, BlockedSteps: 1, Seed: 7), result);
        CollectionAssert.AreEqual(world.Objects.ToArray(), listener.InitialStates.Single().Objects.ToArray());
        string[] expectedSteps =
        [
            "1 1 Right Blocked ",
            "2 1 Up Moved 1 to (0, 1)",
            "3 1 Stay Stayed ",
            "4 2 Right Moved 1 to (1, 1)",
            "5 2 Right Moved 1 to (2, 1)",
        ];
        CollectionAssert.AreEqual(expectedSteps, listener.Steps.Select(Describe).ToArray());
        int[] expectedStepsLeft = [3, 2, 1, 3, 2];
        CollectionAssert.AreEqual(
            expectedStepsLeft,
            decisions.Observations.Select(observation => observation.StepsLeftInTurn).ToArray());
    }

    private static string Describe(EpisodeStep step)
    {
        var changes = step.Changes.Select(change => $"{change.ObjectId} to ({change.Position.X}, {change.Position.Y})");
        return $"{step.Number} {step.Turn} {step.Action} {step.Result} {string.Join(", ", changes)}";
    }
}
