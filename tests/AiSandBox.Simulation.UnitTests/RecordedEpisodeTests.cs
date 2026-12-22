using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The state after a step, and recordings that contradict themselves.</summary>
[TestClass]
public sealed class RecordedEpisodeTests
{
    private static readonly WorldState World = TextWorld.Parse("..E/A#.");

    [TestMethod]
    public void StateAfterAStepHasAllChangesUpToIt()
    {
        var recorded = new RecordedEpisode(
            World, [Step(1, new Position(0, 1)), Step(2), Step(3, new Position(1, 1)), Step(4, new Position(2, 1))]);

        string[] expected = ["(0, 0)", "(0, 1)", "(0, 1)", "(1, 1)", "(2, 1)"];
        for (var step = 0; step <= 4; step++)
        {
            Assert.AreEqual(
                TextWorld.Describe(World).Replace("Actor 1 at (0, 0)", $"Actor 1 at {expected[step]}", StringComparison.Ordinal),
                TextWorld.Describe(recorded.GetStateAfter(step)));
        }

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => recorded.GetStateAfter(5));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => recorded.GetStateAfter(-1));
    }

    [TestMethod]
    [DataRow(2, DisplayName = "The first number is not 1")]
    [DataRow(1, 3, DisplayName = "A gap")]
    [DataRow(1, 1, DisplayName = "A repeated number")]
    public void WrongStepNumbersAreUnreadable(params int[] numbers) =>
        AssertUnreadable(World, [.. numbers.Select(number => Step(number))]);

    [TestMethod]
    public void UnknownOrRepeatedObjectIsUnreadable()
    {
        AssertUnreadable(World, [Step(1) with { Changes = [new ObjectMove(9, new Position(0, 1))] }]);
        AssertUnreadable(World, [Step(1) with { ActorId = new ActorId(9) }]);
        AssertUnreadable(World with { Objects = [.. World.Objects, World.Objects[0]] }, []);
    }

    private static EpisodeStep Step(int number, Position? target = null) => new(
        number,
        Turn: 1,
        new ActorId(1),
        ActorAction.Up,
        target is null ? StepResult.Blocked : StepResult.Moved,
        target is { } position ? [new ObjectMove(1, position)] : []);

    private static void AssertUnreadable(WorldState state, IReadOnlyList<EpisodeStep> steps) => Assert.AreEqual(
        ErrorCodes.RecordingUnreadable,
        Assert.ThrowsExactly<RecordingUnreadableException>(() => new RecordedEpisode(state, steps)).Code);
}
