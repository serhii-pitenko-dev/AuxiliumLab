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

    /// <summary>Spec 0021, requirement 11: the number that was used is not one that was requested.</summary>
    [TestMethod]
    [DataRow(null, null, null)]
    [DataRow(null, 12, 12)]
    [DataRow(5, null, 5)]
    [DataRow(30, 24, 24)]
    public void RequestedThreadsAreKeptNextToTheUsedOnes(int? requested, int? used, int? shown)
    {
        var progress = (Saved(SeriesState.Completed, 100, 40, 10, 5) with { RequestedThreads = requested, UsedThreads = used })
            .ToProgress();

        Assert.AreEqual((requested, shown), (progress.RequestedThreads, progress.Threads));
    }

    /// <summary>Spec 0021, requirement 43: from the exact time, with the failed episodes.</summary>
    [TestMethod]
    [DataRow(2, 1, 1, 0.5, 0.125)]
    [DataRow(0, 0, 3, 7.5, 2.5)]
    [DataRow(0, 0, 0, 7.5, null)]
    public void TimePerEpisodeIsExact(int won, int lost, int failed, double seconds, double? expected)
    {
        var progress = (Saved(SeriesState.Stopped, 100, 0, 0, seconds) with { Won = won, Lost = lost, Failed = failed }).ToProgress();

        Assert.AreEqual(expected, progress.SecondsPerEpisode);
        Assert.AreEqual(1, progress.UsedThreads);
    }

    /// <summary>Spec 0021, AC-56: 7 episodes, one of them failed, in 1,234,567 ticks. Milliseconds would give another number.</summary>
    [TestMethod]
    public void TimePerEpisodeUsesEveryTick()
    {
        var progress = (Saved(SeriesState.Completed, 7, 0, 0, 0) with
        {
            Won = 4, Lost = 2, Failed = 1, RunningTime = TimeSpan.FromTicks(1_234_567),
        }).ToProgress();

        Assert.AreEqual(0, progress.RunningSeconds);
        Assert.AreEqual(0.1234567 / 7, progress.SecondsPerEpisode!.Value, 1e-12);
    }

    private static SeriesProgress Progress(SeriesState state, int episodes, int before, int inTheRun, double seconds) =>
        Saved(state, episodes, before, inTheRun, seconds).ToProgress();

    private static SavedSeries Saved(SeriesState state, int episodes, int before, int inTheRun, double seconds) =>
        new()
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
        };
}
