using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The shortest path in the result of an episode. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class ShortestPathTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("AE", 1, DisplayName = "Exit next to the actor")]
    [DataRow("...E/..../A...", 5, DisplayName = "Free grid")]
    [DataRow("A#E/.#./...", 6, DisplayName = "Detour around blocks")]
    [DataRow("E#.../.#.#./...#A", 10, DisplayName = "Only way, with turns back")]
    public async Task ResultHasTheKnownShortestPath(string world, int expected)
    {
        var setup = new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse(world), MaxTurns = 1 };

        var result = await Episodes.RunAsync(
            new ScriptedDecisionService(ActorAction.Stay), setup, new RecordingListener(), TestContext.CancellationToken);

        Assert.AreEqual(expected, result.ShortestPath);
    }
}
