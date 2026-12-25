using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0015, requirement 6.</summary>
[TestClass]
public sealed class ProposedStagesTests
{
    [TestMethod]
    [DataRow(10, 10, "10x10")]
    [DataRow(19, 10, "19x10")]
    [DataRow(20, 20, "10x10 20x20")]
    [DataRow(30, 30, "10x10 20x20 30x30")]
    [DataRow(35, 35, "12x12 23x23 35x35")]
    [DataRow(50, 10, "13x10 25x10 38x10 50x10")]
    [DataRow(10, 50, "10x13 10x25 10x38 10x50")]
    [DataRow(100, 30, "25x10 50x15 75x23 100x30")]
    [DataRow(100, 100, "25x25 50x50 75x75 100x100")]
    [DataRow(150, 100, "38x25 75x50 113x75 150x100")]
    public void MapHasTheStagesOfTheSpec(int width, int height, string expected) => Assert.AreEqual(
        expected, string.Join(' ', ProposedStages.Create(width, height, 3).Select(stage => $"{stage.Width}x{stage.Height}")));

    [TestMethod]
    [DataRow(3, new[] { 760, 1500, 2260, 3000 })]
    [DataRow(10, new[] { 760, 1500, 2000, 2000 })]
    public void TurnsFollowTheLongerSideUpToTheLongestEpisode(int speed, int[] expected)
    {
        var stages = ProposedStages.Create(150, 100, speed);

        Assert.AreSequenceEqual(expected, stages.Select(stage => stage.MaxTurns));
        Assert.IsTrue(stages.All(stage => stage.Episodes == 10_000));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(10)]
    public void EveryProposalIsValidAndEndsWithItsMap(int speed)
    {
        var settings = new TrainingSettings { ActorSpeed = speed };
        for (var width = 10; width <= 150; width++)
        {
            for (var height = 10; height <= 100; height++)
            {
                var stages = ProposedStages.Create(width, height, speed);

                TrainingSettingsValidator.CheckStages(settings, stages);
                Assert.IsInRange(1, 4, stages.Count);
                Assert.AreEqual((width, height), (stages[^1].Width, stages[^1].Height));
                Assert.IsTrue(stages.Zip(stages.Skip(1)).All(pair =>
                    pair.First.Width <= pair.Second.Width && pair.First.Height <= pair.Second.Height));
            }
        }
    }
}
