using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>What is calculated from a saved series: whole seconds, speed and time left.</summary>
[TestClass]
public sealed class SavedSeriesTests
{
    [TestMethod]
    [DataRow(100, 40, 10, 5.0, 25L)]
    [DataRow(1_000_000, 3, 7, 0.7, 99_999L, DisplayName = "999,990 left at 10 per second")]
    [DataRow(4, 0, 3, 10.0, 4L, DisplayName = "3.33 is rounded up")]
    [DataRow(1_000_000, 0, 1, 10_000_000.0, 9_999_990_000_000L, DisplayName = "More than 64 bits in between")]
    public void TimeLeftIsExact(int episodes, int before, int inTheRun, double seconds, long expected) =>
        Assert.AreEqual(expected, Progress(SeriesState.Running, episodes, before, inTheRun, seconds).SecondsLeft);

    [TestMethod]
    public void TimeLeftIsOnlyThereWhileRunningAndSpeedOnlyWithEpisodes()
    {
        var stopped = Progress(SeriesState.Stopped, 100, 40, 10, 5.9);
        Assert.AreEqual(5, stopped.RunningSeconds);
        Assert.IsNotNull(stopped.EpisodesPerSecond);
        Assert.IsNull(stopped.SecondsLeft);

        foreach (var withoutSpeed in new[]
        {
            Progress(SeriesState.Running, 100, 40, 0, 5), Progress(SeriesState.Running, 100, 40, 10, 0),
        })
        {
            Assert.IsNull(withoutSpeed.EpisodesPerSecond);
            Assert.IsNull(withoutSpeed.SecondsLeft);
        }
    }

    private static SeriesProgress Progress(SeriesState state, int episodes, int before, int inTheRun, double seconds) =>
        new SavedSeries
        {
            Id = 1,
            State = state,
            Settings = new SeriesSettings { Episodes = episodes },
            ModelName = null,
            DeletedModelName = null,
            EnemyModelName = null,
            DeletedEnemyModelName = null,
            ReadyMap = null,
            Recording = null,
            Recordings = 0,
            Seed = 1,
            RequestedThreads = null,
            UsedThreads = 1,
            Won = before + inTheRun,
            Lost = 0,
            Failed = 0,
            RunningTime = TimeSpan.FromSeconds(seconds),
            LatestRunEpisodes = inTheRun,
            LatestRunTime = TimeSpan.FromSeconds(seconds),
            Created = default,
            FirstStarted = null,
            Ended = null,
            FailureReason = null,
            LastErrorCode = null,
            Queue = null,
        }.ToProgress();
}
