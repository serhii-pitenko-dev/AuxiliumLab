using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

[TestClass]
public sealed class EpisodeRunnerTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task ReadyWorldIsPlayedToTheExit()
    {
        var world = TextWorld.Parse("..E/A#.");
        var decisions = new ScriptedDecisionService(
            ActorAction.Right, ActorAction.Up, ActorAction.Stay, ActorAction.Right, ActorAction.Right);
        var listener = new RecordingListener();

        var result = await Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = 7, InitialState = world },
            listener,
            TestContext.CancellationToken);

        Assert.AreEqual(
            new EpisodeResult(EpisodeOutcome.ExitReached, Turns: 2, Steps: 5, BlockedSteps: 1, Seed: 7, ShortestPath: 3),
            result);
        Assert.AreEqual(TextWorld.Describe(world), TextWorld.Describe(listener.InitialStates.Single()));
        string[] expectedSteps =
        [
            "1 1 actor 1 Right Blocked",
            "2 1 actor 1 Up Moved 1 to (0, 1)",
            "3 1 actor 1 Stay Stayed",
            "4 2 actor 1 Right Moved 1 to (1, 1)",
            "5 2 actor 1 Right Moved 1 to (2, 1)",
        ];
        CollectionAssert.AreEqual(expectedSteps, listener.Steps.Select(TextWorld.Describe).ToArray());
        int[] expectedStepsLeft = [3, 2, 1, 3, 2];
        CollectionAssert.AreEqual(
            expectedStepsLeft,
            decisions.Observations.Select(observation => observation.StepsLeftInTurn).ToArray());
    }
}
