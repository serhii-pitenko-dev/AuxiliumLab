using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The transitions, the counters and the rule for the final state.</summary>
[TestClass]
public sealed class SeriesTests
{
    private const int FailedEpisodesLimit = 10;
    private const long FirstPosition = 1;
    private const long EndOfQueue = 7;

    private static readonly ProcessorCount Processors = new(8);
    private static readonly DateTimeOffset Created = new(2026, 12, 22, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Started = Created.AddMinutes(1);
    private static readonly DateTimeOffset Later = Created.AddHours(2);

    private static readonly SeriesSettings OnReadyMap = new() { Episodes = 5, Map = null };

    [TestMethod]
    public void NewSeriesIsQueuedWithItsSettings()
    {
        var settings = new SeriesSettings { Episodes = 5, EnemyAmount = EnemyAmount.Fixed(0) };

        var series = Series.Create(
            settings, readyMap: null, recording: null, seed: -3, threads: 8, Processors, FirstPosition, Created);

        Assert.AreEqual(SeriesState.Queued, series.State);
        Assert.AreEqual((settings, -3L, FirstPosition, Created), (series.Settings, series.Seed, series.QueuePosition, series.Created));
        Assert.AreEqual((8, null), (series.RequestedThreads, series.UsedThreads));
        Assert.AreEqual((0, 0, 0, 5), (series.Won, series.Lost, series.Failed, series.Left));
        Assert.IsNull(series.FirstStarted);
        Assert.IsNull(series.Ended);
    }

    [TestMethod]
    public void DefaultsAreThoseOfAnEpisode()
    {
        var series = new SeriesSettings { Episodes = 1 };
        var episode = new EpisodeSetup { Seed = 1 };

        Assert.AreEqual(new MapSettings(), series.Map);
        Assert.AreEqual(
            (episode.MaxTurns, episode.ActorSpeed, episode.VisionRadius, episode.ActorBrain),
            (series.MaxTurns, series.ActorSpeed, series.VisionRadius, series.ActorBrain));
    }

    [TestMethod]
    [DataRow("Episodes", 0)]
    [DataRow("Episodes", 1_000_001)]
    [DataRow("Threads", 0)]
    [DataRow("Threads", 9)]
    [DataRow("Width", 151)]
    [DataRow("MaxTurns", 0)]
    [DataRow("ActorSpeed", 11)]
    [DataRow("VisionRadius", -2)]
    [DataRow("VisionRadius", 101)]
    [DataRow("ActorBrain", 99)]
    public void SettingOutsideItsLimitsIsRejected(string setting, int value)
    {
        var settings = new SeriesSettings { Episodes = 5 };
        int? threads = null;
        switch (setting)
        {
            case "Episodes":
                settings = settings with { Episodes = value };
                break;
            case "Threads":
                threads = value;
                break;
            case "Width":
                settings = settings with { Map = new MapSettings { Width = value } };
                break;
            case "MaxTurns":
                settings = settings with { MaxTurns = value };
                break;
            case "ActorSpeed":
                settings = settings with { ActorSpeed = value };
                break;
            case "VisionRadius":
                settings = settings with { VisionRadius = value };
                break;
            default:
                settings = settings with { ActorBrain = (BrainKind)value };
                break;
        }

        var exception = Assert.ThrowsExactly<InvalidEpisodeSetupException>(
            () => Series.Create(settings, null, null, 1, threads, Processors, FirstPosition, Created));

        Assert.AreEqual(setting, exception.Setting);
    }

    /// <summary>The database would refuse a longer one, which would look like a loss.</summary>
    [TestMethod]
    [DataRow(1, true)]
    [DataRow(100, true)]
    [DataRow(0, false)]
    [DataRow(101, false)]
    public void RequestKeyHasALimitedLength(int length, bool allowed)
    {
        var key = new string('k', length);
        if (allowed)
        {
            Assert.AreEqual(key, Create().RequestKey);
        }
        else
        {
            Assert.AreEqual("RequestKey", Assert.ThrowsExactly<InvalidEpisodeSetupException>(Create).Setting);
        }

        Series Create() => Series.Create(
            new SeriesSettings { Episodes = 1 }, null, null, 1, null, Processors, FirstPosition, Created, key);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(1_000_000)]
    public void LimitsOfTheEpisodesAreAccepted(int episodes) =>
        Assert.AreEqual(episodes, New(episodes).Left);

    [TestMethod]
    [DataRow(SeriesState.Queued)]
    [DataRow(SeriesState.Interrupted)]
    public void SeriesWithoutARunIsStopped(SeriesState state)
    {
        var series = InState(state);

        series.Stop();

        Assert.AreEqual(SeriesState.Stopped, series.State);
        Assert.IsNull(series.Ended);
    }

    [TestMethod]
    [DataRow(SeriesState.Stopped)]
    [DataRow(SeriesState.Completed)]
    [DataRow(SeriesState.Failed)]
    public void StopIsAConflict(SeriesState state) => AssertConflict(state, series => series.Stop());

    [TestMethod]
    public void RunningSeriesIsStoppedOnlyByTheEndOfItsRun()
    {
        var series = InState(SeriesState.Running);

        Assert.ThrowsExactly<InvalidOperationException>(series.Stop);
        Assert.AreEqual(SeriesState.Running, series.State);
        series.EndRun(RunEndRequest.Stop, FailedEpisodesLimit, Later);

        Assert.AreEqual(SeriesState.Stopped, series.State);
        Assert.IsNull(series.Ended);
    }

    [TestMethod]
    [DataRow(SeriesState.Stopped, EndOfQueue)]
    [DataRow(SeriesState.Interrupted, FirstPosition)]
    public void ResumedSeriesIsQueued(SeriesState state, long expectedPosition)
    {
        var series = InState(state);

        series.Resume(threads: null, Processors, EndOfQueue);

        Assert.AreEqual((SeriesState.Queued, expectedPosition), (series.State, series.QueuePosition));
    }

    [TestMethod]
    [DataRow(SeriesState.Queued)]
    [DataRow(SeriesState.Running)]
    [DataRow(SeriesState.Completed)]
    [DataRow(SeriesState.Failed)]
    public void ResumeIsAConflict(SeriesState state) =>
        AssertConflict(state, series => series.Resume(threads: 2, Processors, EndOfQueue));

    [TestMethod]
    public void ResumeKeepsResultsAndForgetsFailures()
    {
        var series = New(episodes: 10);
        series.Start(4, Started);
        series.AddProgress(Results(won: 2, lost: 1), failures: 3, "Broken", TimeSpan.FromSeconds(1));
        series.EndRun(RunEndRequest.Stop, FailedEpisodesLimit, Later);
        Assert.AreEqual((3, "Broken", 4), (series.Failed, series.LastErrorCode, series.Left));

        series.Resume(threads: null, Processors, EndOfQueue);

        Assert.AreEqual((2, 1, 0, 7), (series.Won, series.Lost, series.Failed, series.Left));
        Assert.IsNull(series.LastErrorCode);
    }

    [TestMethod]
    public void ThreadsOfAResumeReplaceTheRequestedOnes()
    {
        var series = Series.Create(
            new SeriesSettings { Episodes = 5 }, readyMap: null, recording: null, 1, threads: 3, Processors, FirstPosition, Created);
        series.Start(3, Started);
        series.Interrupt();

        series.Resume(threads: null, Processors, EndOfQueue);
        Assert.AreEqual((3, null), (series.RequestedThreads, series.UsedThreads));

        series.Stop();
        Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => series.Resume(threads: 9, Processors, EndOfQueue));
        Assert.AreEqual(SeriesState.Stopped, series.State);
        series.Resume(threads: 2, Processors, EndOfQueue);
        Assert.AreEqual(2, series.RequestedThreads);
    }

    [TestMethod]
    public void TimesAndCountersOfTheLatestRunStartAgain()
    {
        var series = New(episodes: 100);
        series.Start(1, Started);
        series.AddProgress(Results(won: 30, lost: 10), 0, null, TimeSpan.FromSeconds(10));
        series.EndRun(RunEndRequest.Stop, FailedEpisodesLimit, Later);
        series.Resume(null, Processors, EndOfQueue);

        series.Start(1, Later);
        Assert.AreEqual((0, TimeSpan.Zero), (series.LatestRunEpisodes, series.LatestRunTime));
        series.AddProgress(Results(won: 4, lost: 5), 1, "Broken", TimeSpan.FromSeconds(5));

        Assert.AreEqual((TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(5)), (series.RunningTime, series.LatestRunTime));
        Assert.AreEqual((10, 50), (series.LatestRunEpisodes, series.Left));
        Assert.AreEqual(Started, series.FirstStarted);
    }

    /// <summary>What the episodes gave counts more than the request.</summary>
    [TestMethod]
    [DataRow(20, 0, 0, nameof(RunEndRequest.None), SeriesState.Completed, null)]
    [DataRow(0, 20, 0, nameof(RunEndRequest.None), SeriesState.Completed, null, DisplayName = "Every episode lost")]
    [DataRow(10, 9, 1, nameof(RunEndRequest.Stop), SeriesState.Completed, null, DisplayName = "Stop after the last episode")]
    [DataRow(10, 9, 1, nameof(RunEndRequest.Shutdown), SeriesState.Completed, null, DisplayName = "Shutdown after the last episode")]
    [DataRow(5, 0, 10, nameof(RunEndRequest.None), SeriesState.Failed, SeriesFailureReason.FailedEpisodesLimitReached)]
    [DataRow(5, 0, 10, nameof(RunEndRequest.Stop), SeriesState.Failed, SeriesFailureReason.FailedEpisodesLimitReached)]
    [DataRow(10, 0, 10, nameof(RunEndRequest.None), SeriesState.Failed, SeriesFailureReason.FailedEpisodesLimitReached)]
    [DataRow(5, 5, 9, nameof(RunEndRequest.Stop), SeriesState.Stopped, null)]
    [DataRow(5, 5, 9, nameof(RunEndRequest.Shutdown), SeriesState.Running, null)]
    public void EndOfARunIsDecidedByTheEpisodes(
        int won, int lost, int failed, string request, SeriesState expected, SeriesFailureReason? reason)
    {
        var series = New(episodes: 20);
        series.Start(1, Started);
        series.AddProgress(Results(won, lost), failed, "Broken", TimeSpan.FromSeconds(1));

        series.EndRun(Enum.Parse<RunEndRequest>(request), FailedEpisodesLimit, Later);

        Assert.AreEqual((expected, reason), (series.State, series.FailureReason));
        DateTimeOffset? ended = expected is SeriesState.Completed or SeriesState.Failed ? Later : null;
        Assert.AreEqual(ended, series.Ended);
    }

    [TestMethod]
    [DataRow(0, SeriesState.Failed)]
    [DataRow(1, SeriesState.Completed)]
    public void OneValidResultOfAnyRunIsEnough(int wonInTheFirstRun, SeriesState expected)
    {
        var series = New(episodes: 5);
        series.Start(1, Started);
        series.AddProgress(Results(wonInTheFirstRun, 0), 0, null, TimeSpan.Zero);
        series.Interrupt();
        series.Resume(null, Processors, EndOfQueue);
        series.Start(1, Later);

        series.AddProgress([], 5 - wonInTheFirstRun, "Broken", TimeSpan.Zero);
        series.EndRun(RunEndRequest.None, FailedEpisodesLimit, Later);

        Assert.AreEqual(expected, series.State);
        Assert.AreEqual(expected == SeriesState.Failed ? SeriesFailureReason.NoValidResult : null, series.FailureReason);
        Assert.AreEqual("Broken", series.LastErrorCode);
    }

    [TestMethod]
    public void WorkerFaultHasItsOwnReason()
    {
        var series = InState(SeriesState.Running);

        series.EndByWorkerFault(Later);

        Assert.AreEqual(
            (SeriesState.Failed, SeriesFailureReason.WorkerFault, Later),
            (series.State, series.FailureReason, series.Ended));
    }

    [TestMethod]
    [DataRow(SeriesState.Queued)]
    [DataRow(SeriesState.Stopped)]
    [DataRow(SeriesState.Interrupted)]
    [DataRow(SeriesState.Completed)]
    [DataRow(SeriesState.Failed)]
    public void OnlyARunningSeriesTakesTheProgressOfARun(SeriesState state)
    {
        var series = InState(state);

        Assert.ThrowsExactly<InvalidOperationException>(() => series.AddProgress([], 0, null, TimeSpan.Zero));
        Assert.ThrowsExactly<InvalidOperationException>(
            () => series.EndRun(RunEndRequest.Stop, FailedEpisodesLimit, Later));
        Assert.ThrowsExactly<InvalidOperationException>(() => series.EndByWorkerFault(Later));
        Assert.ThrowsExactly<InvalidOperationException>(series.Interrupt);
        Assert.AreEqual(state, series.State);
    }

    [TestMethod]
    public void RunThatEndsByItselfWithEpisodesLeftIsAFault()
    {
        var series = InState(SeriesState.Running);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => series.EndRun(RunEndRequest.None, FailedEpisodesLimit, Later));
    }

    [TestMethod]
    public void MoreProgressThanEpisodesIsAFault()
    {
        var series = New(episodes: 3);
        series.Start(1, Started);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => series.AddProgress(Results(won: 2, lost: 1), 1, "Broken", TimeSpan.Zero));
        Assert.AreEqual(3, series.Left);
    }

    [TestMethod]
    public void SeriesOnAReadyMapKnowsItsSourceAndItsRecording()
    {
        var from = new RecordingStep(12, 345, 40);
        var recording = new RecordingSettings { StepsTo = 9 };

        var series = Series.Create(
            OnReadyMap, ReadyMap.Create(TextWorld.Parse("..E/A#."), from), recording, 1, threads: null, Processors,
            FirstPosition, Created);

        Assert.AreEqual(new ReadyMapSource { Width = 3, Height = 2, EnemyCount = 0, From = from }, series.ReadyMap);
        Assert.AreEqual(recording, series.Recording);
        Assert.IsNull(series.Settings.Map);
    }

    [TestMethod]
    public void SeriesHasExactlyOneSourceOfItsMaps()
    {
        var readyMap = ReadyMap.Create(TextWorld.Parse("..E/A#."), from: null);

        foreach (var (settings, map) in new[] { (OnReadyMap, null), (new SeriesSettings { Episodes = 5 }, readyMap) })
        {
            var exception = Assert.ThrowsExactly<InvalidEpisodeSetupException>(
                () => Series.Create(settings, map, null, 1, null, Processors, FirstPosition, Created));

            Assert.AreEqual("Map", exception.Setting);
        }
    }

    [TestMethod]
    public void WrongRecordingSettingIsRejected()
    {
        var exception = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Series.Create(
            new SeriesSettings { Episodes = 5 }, null, new RecordingSettings { Maximum = 0 }, 1, null, Processors,
            FirstPosition, Created));

        Assert.AreEqual("Maximum", exception.Setting);
    }

    [TestMethod]
    [DataRow(false, "Map")]
    [DataRow(true, "StartFrom")]
    public void ProblemOfAReadyMapNamesItsSource(bool fromRecording, string setting)
    {
        var from = fromRecording ? new RecordingStep(1, 1, 7) : null;

        var exception = Assert.ThrowsExactly<InvalidEpisodeSetupException>(
            () => ReadyMap.Create(TextWorld.Parse("..X/.#."), from));

        Assert.AreEqual(setting, exception.Setting);
        Assert.AreEqual($"{setting} is not valid: the actor is already on the exit.", exception.Message);
    }

    [TestMethod]
    public void QueuedSeriesWithAnUnreadableMapFails()
    {
        var series = InState(SeriesState.Queued);

        series.EndByUnreadableMap(Later);

        Assert.AreEqual(
            (SeriesState.Failed, SeriesFailureReason.ReadyMapUnreadable, Later),
            (series.State, series.FailureReason, series.Ended));
        Assert.IsNull(series.FirstStarted);
    }

    [TestMethod]
    [DataRow(SeriesState.Running)]
    [DataRow(SeriesState.Stopped)]
    [DataRow(SeriesState.Interrupted)]
    [DataRow(SeriesState.Completed)]
    [DataRow(SeriesState.Failed)]
    public void OnlyAQueuedSeriesFailsByItsMap(SeriesState state)
    {
        var series = InState(state);

        Assert.ThrowsExactly<InvalidOperationException>(() => series.EndByUnreadableMap(Later));
        Assert.AreEqual(state, series.State);
    }

    private static Series New(int episodes) =>
        Series.Create(
            new SeriesSettings { Episodes = episodes }, readyMap: null, recording: null, 1, threads: null, Processors, FirstPosition,
            Created);

    private static Series InState(SeriesState state)
    {
        var series = New(episodes: 1);
        if (state == SeriesState.Queued)
        {
            return series;
        }

        series.Start(1, Started);
        switch (state)
        {
            case SeriesState.Stopped:
                series.EndRun(RunEndRequest.Stop, FailedEpisodesLimit, Later);
                break;
            case SeriesState.Interrupted:
                series.Interrupt();
                break;
            case SeriesState.Completed:
                series.AddProgress(Results(won: 1, lost: 0), 0, null, TimeSpan.Zero);
                series.EndRun(RunEndRequest.None, FailedEpisodesLimit, Later);
                break;
            case SeriesState.Failed:
                series.EndByWorkerFault(Later);
                break;
        }

        Assert.AreEqual(state, series.State);
        return series;
    }

    private static SeriesEpisodeResult[] Results(int won, int lost) =>
    [
        .. Enumerable.Range(1, won + lost).Select(number => new SeriesEpisodeResult(
            seriesId: 0,
            number,
            number <= won ? EpisodeOutcome.ExitReached : EpisodeOutcome.TurnLimitReached,
            caughtBy: null,
            turns: 1,
            steps: 1,
            allSteps: 1,
            blockedSteps: 0,
            shortestPath: 1,
            walkedIntoEnemy: false,
            enemyStepsBlockedByEnemy: 0)),
    ];

    private static void AssertConflict(SeriesState state, Action<Series> command)
    {
        var series = InState(state);
        var before = (series.QueuePosition, series.RequestedThreads, series.UsedThreads, series.Won, series.Ended);

        var exception = Assert.ThrowsExactly<SeriesStateException>(() => command(series));

        Assert.AreEqual(ErrorCodes.SeriesStateConflict, exception.Code);
        Assert.AreEqual(state, series.State);
        Assert.AreEqual(before, (series.QueuePosition, series.RequestedThreads, series.UsedThreads, series.Won, series.Ended));
    }
}
