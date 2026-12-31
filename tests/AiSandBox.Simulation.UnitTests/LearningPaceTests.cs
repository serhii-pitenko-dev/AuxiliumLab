using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0021, requirement 9. The numbers are calculated by hand.</summary>
[TestClass]
public sealed class LearningPaceTests
{
    private readonly LearningPace pace = new();

    /// <summary>Thirty episodes can lie inside one rollout: three learnings are used.</summary>
    [TestMethod]
    public void ThreeLearningsAreNeededAlsoWithManyEpisodes()
    {
        Start(episodes: 1000, waiting: 2000);
        Learn(ended: 30, second: 10);
        Learn(ended: 60, second: 20);
        Assert.AreEqual(TimeLeft.NotKnown, pace.GetTimeLeft(60));

        Learn(ended: 90, second: 45);

        // 45 s for 90 episodes. What was played since the last learning is not missing any more.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 455, 1455, 90, 3, 0.5), pace.GetTimeLeft(90));
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 450, 1450, 90, 3, 0.5), pace.GetTimeLeft(100));
    }

    [TestMethod]
    public void ThirtyEpisodesAreNeededAlsoWithManyLearnings()
    {
        Start(episodes: 100, waiting: 0);
        for (var learning = 1; learning <= 5; learning++)
        {
            Learn(ended: 5 * learning, second: 10 * learning);
        }

        Assert.AreEqual(TimeLeft.NotKnown, pace.GetTimeLeft(25));
        Learn(ended: 30, second: 60);

        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 140, null, 30, 6, 2), pace.GetTimeLeft(30));
    }

    /// <summary>A slow one at the beginning leaves the window; the time of a learning without an ended episode counts.</summary>
    [TestMethod]
    public void WindowHasTheLatestLearnings()
    {
        Start(episodes: 200, waiting: 0);
        Learn(ended: 10, second: 1000);
        Learn(ended: 20, second: 1010);
        Learn(ended: 20, second: 1025);
        Learn(ended: 30, second: 1050);
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 5950, null, 30, 4, 35), pace.GetTimeLeft(30));

        Learn(ended: 40, second: 1060);

        // The last four have 30 episodes in 60 s; the last three would have only 20.
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 320, null, 30, 4, 2), pace.GetTimeLeft(40));
    }

    [TestMethod]
    public void EveryStageBeginsAgainAndFinishes()
    {
        Start(episodes: 90, waiting: 300);
        Learn(ended: 90, second: 30);
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, null, 0, 0, null), pace.GetTimeLeft(90));
        Learn(ended: 90, second: 40);
        Learn(ended: 95, second: 95);
        Assert.AreEqual(new TimeLeft(TimeLeftState.Finishing, null, 300, 95, 3, 1), pace.GetTimeLeft(95));

        Start(episodes: 300, waiting: 0, second: 200);

        Assert.AreEqual(TimeLeft.NotKnown, pace.GetTimeLeft(0));
        Learn(ended: 10, second: 210);
        Learn(ended: 20, second: 220);
        Learn(ended: 30, second: 230);
        Assert.AreEqual(new TimeLeft(TimeLeftState.Known, 270, null, 30, 3, 1), pace.GetTimeLeft(30));
    }

    private void Start(long episodes, long waiting, int second = 0) =>
        pace.StartStage(episodes, waiting, TimeSpan.FromSeconds(second));

    private void Learn(long ended, int second) => pace.AddLearning(ended, TimeSpan.FromSeconds(second));
}
