using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The worker and the commands together, on a database in memory. No test waits for time to pass.</summary>
[TestClass]
public sealed class SeriesWorkerTests
{
    private const long Seed = 42;
    private const long OtherSeed = 43;

    [TestMethod]
    [DataRow(1)]
    [DataRow(8)]
    public async Task SeriesRunsToCompletedWithEveryResultOnce(int threads)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var id = await host.StartAsync(episodes: 2_500, Seed, threads);
        await host.Log.UntilAsync(LogLevel.Information, "completed");

        host.AssertResults(id, Enumerable.Range(1, 2_500));
        var series = host.Store.Find(id)!;
        Assert.AreEqual(
            (SeriesState.Completed, 1_667, 833, 0, 0),
            (series.State, series.Won, series.Lost, series.Failed, series.Left));
        Assert.IsTrue(host.Store.Saves.All(save => save.Results <= SeriesRun.BatchSize));

        // The last results and the new state are one transaction.
        Assert.IsFalse(host.Store.Saves.Any(
            save => save.Series.Any(saved => saved is { State: SeriesState.Running, Left: 0 })));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, "accepted"));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, "started"));
    }

    [TestMethod]
    public async Task LinesOfAnEpisodeHaveItsIdsAndOtherLinesHaveNone()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var id = await host.StartAsync(episodes: 20, Seed, threads: 2);
        await host.Log.UntilAsync(LogLevel.Information, "completed");

        var steps = host.Log.Find(LogLevel.Debug, "Step 1 ");
        CollectionAssert.AreEquivalent(
            Enumerable.Range(1, 20).ToList(), steps.Select(entry => (int)entry.Scope["EpisodeNumber"]!).ToList());
        Assert.IsTrue(steps.All(entry => Equals(entry.Scope["SeriesId"], id)));
        Assert.IsTrue(
            host.Log.Entries.Where(entry => entry.Level > LogLevel.Debug).All(entry => entry.Scope.Count == 0));
    }

    [TestMethod]
    public async Task StoppedSeriesKeepsFinishedEpisodesAndResumesTheOthers()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 5;
        var id = await host.StartAsync(episodes: 9, Seed, threads: 4);
        await host.Brain.UntilStartedAsync(9);

        await host.StopAsync(id);

        Assert.AreEqual(SeriesState.Stopped, host.Store.Find(id)!.State);
        host.AssertResults(id, Enumerable.Range(1, 5));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, "stopped"));

        // The second stop sees the saved state, not the run that has ended.
        await Assert.ThrowsExactlyAsync<SeriesStateException>(() => host.StopAsync(id));

        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, Enumerable.Range(1, 9));
        CollectionAssert.AreEquivalent(
            Enumerable.Range(6, 4).ToArray(), host.Brain.Started.Skip(9).Select(key => key.Number).ToArray());
    }

    [TestMethod]
    public async Task StopDuringTheLastSaveIsAConflictAndTheSeriesIsCompleted()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Completed));
        var id = await host.StartAsync(episodes: 3, Seed);
        await lastSave.Reached;

        var stop = host.StopAsync(id);
        Assert.IsFalse(stop.IsCompleted);
        lastSave.Release();

        await Assert.ThrowsExactlyAsync<SeriesStateException>(() => stop);
        Assert.AreEqual(SeriesState.Completed, host.Store.Find(id)!.State);
        host.AssertResults(id, [1, 2, 3]);
    }

    [TestMethod]
    public async Task LimitOfFailuresIsExactWhenSeveralThreadsFailAtOnce()
    {
        for (var round = 0; round < 20; round++)
        {
            await using var host = new SeriesTestHost();
            host.Settings["Series:FailedEpisodesLimit"] = "3";
            await host.StartReadyWorkerAsync();
            host.Brain.Holds = key => key.SeriesSeed == Seed && key.Number > 2;
            var id = await host.StartAsync(episodes: 1_000, Seed, threads: 8);
            var next = await host.StartAsync(episodes: 1, OtherSeed);
            await host.Brain.UntilStartedAsync(10);

            Parallel.For(3, 11, number => host.Brain.Fail(
                new EpisodeKey(Seed, number), new InvalidOperationException("planned failure")));
            await host.Store.UntilStateAsync(next, SeriesState.Completed);

            var series = host.Store.Find(id)!;
            Assert.AreEqual(
                (SeriesState.Failed, SeriesFailureReason.FailedEpisodesLimitReached, 3, "Unexpected"),
                (series.State, series.FailureReason, series.Failed, series.LastErrorCode));
            host.AssertResults(id, [1, 2]);
            var failures = host.Log.Find(LogLevel.Error, "Episode ");
            Assert.HasCount(3, failures);
            Assert.IsTrue(failures.All(entry =>
                entry.Exception is InvalidOperationException && Equals(entry.Scope["SeriesId"], id)));
            Assert.HasCount(4, host.Log.Entries.Where(entry => entry.Level == LogLevel.Error));
        }
    }

    [TestMethod]
    public async Task CancellationOfTheBrainItselfIsAFailedEpisode()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.OnPlay = key =>
        {
            if (key.Number == 2)
            {
                throw new OperationCanceledException("planned failure");
            }
        };

        var id = await host.StartAsync(episodes: 3, Seed);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, [1, 3]);
        Assert.AreEqual(1, host.Store.Find(id)!.Failed);
    }

    [TestMethod]
    public async Task LostDatabaseInterruptsTheSeriesAndIsReportedOnce()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 4;
        var id = await host.StartAsync(episodes: 10, Seed, threads: 2);
        await host.Brain.UntilStartedAsync(6);
        await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
        host.Clock.Advance(SeriesRun.OutcomeLimit);
        await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == 4, "four results are saved");

        // The first command notices the loss; then the run is dropped and the recovery fails several times.
        host.Store.Available = false;
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StartAsync(1, OtherSeed));
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StopAsync(id));
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
            host.Clock.Advance(SeriesWorker.RetryInterval);
        }

        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        Assert.HasCount(1, Warnings(host));
        host.Store.Available = true;
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        var warnings = Warnings(host);
        Assert.HasCount(3, warnings);
        Assert.Contains("is lost: planned", warnings[0]);
        Assert.Contains("interrupted", warnings[1]);
        Assert.Contains("database is back", warnings[2]);
        Assert.AreEqual(SeriesState.Interrupted, host.Store.Find(id)!.State);
        host.AssertResults(id, Enumerable.Range(1, 4));

        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        host.AssertResults(id, Enumerable.Range(1, 10));
    }

    [TestMethod]
    public async Task LastSaveThatIsReportedAsLostCounts()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Completed));
        var id = await host.StartAsync(episodes: 3, Seed);
        await lastSave.Reached;

        lastSave.SaveThenFail(new DatabaseLostException("planned"));
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        Assert.AreEqual(SeriesState.Completed, host.Store.Find(id)!.State);
        host.AssertResults(id, [1, 2, 3]);
        Assert.HasCount(2, Warnings(host));
    }

    [TestMethod]
    public async Task SaveWithoutAnAnswerIsGivenUpAndCannotBeCommittedLater()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Completed));
        var id = await host.StartAsync(episodes: 3, Seed);
        await lastSave.Reached;

        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        Assert.AreEqual(1, host.Store.OpenUnits, "The save that was given up keeps its own unit of work.");
        lastSave.Release();
        await host.Watch.UntilAsync(() => host.Store.OpenUnits == 0, "the late save has ended");

        Assert.AreEqual(SeriesState.Interrupted, host.Store.Find(id)!.State);
        Assert.IsEmpty(host.Store.GetResults(id));
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "no answer within 30 seconds"));
    }

    /// <summary>The recovery has not changed the queued series, so the late start is not rejected.</summary>
    [TestMethod]
    public async Task StartThatIsCommittedAfterTheRecoveryIsInterrupted()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var start = host.Store.HoldSave(save => save.Has(SeriesState.Running));
        var id = await host.StartAsync(episodes: 3, Seed);
        await start.Reached;
        var recovery = host.Store.HoldRead(SeriesState.Running);
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await recovery.Reached;
        var choice = host.Store.HoldRead(SeriesState.Interrupted);
        recovery.Release();
        await choice.Reached;

        start.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Running);
        choice.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Interrupted);

        Assert.IsEmpty(host.Brain.Started);
    }

    /// <summary>
    /// The choice sees the late start as running and interrupts it, or it has read the series as queued, and its own
    /// start of the same series is rejected. In both cases the next series of the queue does not overtake it.
    /// </summary>
    [TestMethod]
    [DataRow(false, DisplayName = "Committed before the choice reads")]
    [DataRow(true, DisplayName = "Committed after the choice has read")]
    public async Task StartThatIsCommittedDuringTheChoiceDoesNotLetTheNextSeriesStart(bool afterReading)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        await host.StartAsync(episodes: 1, Seed);
        await host.Brain.UntilStartedAsync(1);
        var late = await host.StartAsync(episodes: 1, OtherSeed);
        var second = await host.StartAsync(episodes: 1, OtherSeed + 1);
        var start = host.Store.HoldSave(
            save => save.Series.Any(series => series.Id == late && series.State == SeriesState.Running));
        host.Brain.Finish(new EpisodeKey(Seed, 1));
        await start.Reached;
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        var choice = host.Store.HoldRead(SeriesState.Interrupted, afterReading);
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await choice.Reached;

        start.Release();
        await host.Store.UntilStateAsync(late, SeriesState.Running);
        choice.Release();
        await host.Watch.UntilAsync(() => host.Store.OpenUnits == 0, "the choice has ended");

        Assert.AreEqual(SeriesState.Queued, host.Store.Find(second)!.State);
        if (afterReading)
        {
            await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
            host.Clock.Advance(SeriesWorker.RetryInterval);
        }

        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        Assert.AreEqual(SeriesState.Interrupted, host.Store.Find(late)!.State);
        Assert.AreEqual(SeriesState.Queued, host.Store.Find(second)!.State);
        Assert.HasCount(1, host.Brain.Started);

        // The queued series was read by every choice, but never saved again.
        Assert.HasCount(1, host.Store.Saves.Where(save => save.Series.Any(series => series.Id == second)));
    }

    [TestMethod]
    public async Task CancelDuringASaveDeletesEverything()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 4;
        var id = await host.StartAsync(episodes: 10, Seed, threads: 2);
        await host.Brain.UntilStartedAsync(6);
        var heldSave = host.Store.HoldSave(save => save.Results > 0);
        await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
        host.Clock.Advance(SeriesRun.OutcomeLimit);
        await heldSave.Reached;

        var cancel = host.CancelAsync(id);
        Assert.IsFalse(cancel.IsCompleted);
        heldSave.Release();
        await cancel;

        Assert.IsNull(host.Store.Find(id));
        Assert.IsEmpty(host.Store.GetResults(id));
        CollectionAssert.AreEqual(new[] { id }, host.Store.Saves[^1].Removed.ToArray());
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, "cancelled and deleted"));
        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => host.CancelAsync(id));
        Assert.HasCount(6, host.Brain.Started);
    }

    [TestMethod]
    public async Task DeletionThatFailsAfterTheRunWasEndedIsALoss()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 2, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(1);
        var deletion = host.Store.HoldSave(save => save.Removed.Count > 0);

        var cancel = host.CancelAsync(id);
        await deletion.Reached;
        deletion.Fail(new DatabaseLostException("planned"));

        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => cancel);
        await host.Store.UntilStateAsync(id, SeriesState.Interrupted);
        Assert.IsEmpty(host.Log.Find(LogLevel.Information, "cancelled and deleted"));
    }

    [TestMethod]
    public async Task StopAllStopsTheRunningAndTheQueuedSeriesInOneTransaction()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 2;
        var running = await host.StartAsync(episodes: 5, Seed, threads: 1);
        var second = await host.StartAsync(episodes: 1, OtherSeed);
        var third = await host.StartAsync(episodes: 1, OtherSeed + 1);
        await host.Brain.UntilStartedAsync(3);

        await host.StopAllAsync();

        CollectionAssert.AreEquivalent(
            new[] { (running, SeriesState.Stopped), (second, SeriesState.Stopped), (third, SeriesState.Stopped) },
            host.Store.Saves[^1].Series.Select(series => (series.Id, series.State)).ToArray());
        host.AssertResults(running, [1, 2]);
        Assert.HasCount(3, host.Brain.Started);
        Assert.HasCount(3, host.Log.Find(LogLevel.Information, "stopped"));

        // Nothing is left to stop.
        var saves = host.Store.Saves.Count;
        await host.StopAllAsync();
        Assert.HasCount(saves, host.Store.Saves);

        await host.ResumeAsync(third);
        await host.Store.UntilStateAsync(third, SeriesState.Completed);
        Assert.AreEqual(SeriesState.Stopped, host.Store.Find(second)!.State);
    }

    [TestMethod]
    public async Task StopAllDuringTheLastSaveStopsTheOthers()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Completed));
        var running = await host.StartAsync(episodes: 1, Seed);
        var queued = await host.StartAsync(episodes: 1, OtherSeed);
        await lastSave.Reached;

        var stopAll = host.StopAllAsync();
        lastSave.Release();
        await stopAll;

        Assert.AreEqual(SeriesState.Completed, host.Store.Find(running)!.State);
        Assert.AreEqual(SeriesState.Stopped, host.Store.Find(queued)!.State);
        Assert.HasCount(1, host.Brain.Started);
    }

    [TestMethod]
    public async Task ShutdownSavesFinishedEpisodesAndTheNextStartInterrupts()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 4;
        var id = await host.StartAsync(episodes: 10, Seed, threads: 2);
        var queued = await host.StartAsync(episodes: 1, OtherSeed);
        await host.Brain.UntilStartedAsync(6);

        await host.StopWorkerAsync();

        Assert.AreEqual(SeriesState.Running, host.Store.Find(id)!.State);
        host.AssertResults(id, Enumerable.Range(1, 4));
        Assert.AreEqual(0, host.Store.OpenUnits);
        await host.Clock.UntilNoTimerAsync();
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StopAsync(id));

        await using var next = new SeriesTestHost(before: host);
        next.StartWorker();
        await next.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        Assert.AreEqual(SeriesState.Interrupted, next.Store.Find(id)!.State);
        Assert.AreEqual(SeriesState.Queued, next.Store.Find(queued)!.State);
        Assert.IsEmpty(next.Brain.Started);
        Assert.HasCount(1, Warnings(next));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StopAfterTheShutdownHasDecidedTheEndChangesNothing(bool all)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 1;
        var id = await host.StartAsync(episodes: 2, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(2);
        var lastSave = host.Store.HoldSave(save => save.Results > 0);
        var shutdown = host.StopWorkerAsync();
        await lastSave.Reached;

        var stop = all ? host.StopAllAsync() : host.StopAsync(id);
        lastSave.Release();

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => stop);
        await shutdown;
        Assert.AreEqual(SeriesState.Running, host.Store.Find(id)!.State);
        host.AssertResults(id, [1]);
        Assert.IsEmpty(Warnings(host));
    }

    [TestMethod]
    public async Task ShutdownDoesNotWaitForAnAccessWithoutAnAnswer()
    {
        await using var host = new SeriesTestHost();
        var recovery = host.Store.HoldRead(SeriesState.Running);
        host.StartWorker();
        await recovery.Reached;

        await host.StopWorkerAsync();

        Assert.AreEqual(1, host.Store.OpenUnits);
        recovery.Release();
        await host.Watch.UntilAsync(() => host.Store.OpenUnits == 0, "the access that was given up has ended");
    }

    [TestMethod]
    public async Task CommandsFailAtOnceUntilTheRecoveryIsDone()
    {
        await using var host = new SeriesTestHost();
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StartAsync(1, Seed));
        var recovery = host.Store.HoldRead(SeriesState.Running);
        host.StartWorker();
        await recovery.Reached;

        // The recovery holds the lock now.
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StartAsync(1, Seed));
        recovery.Release();
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        await host.StartAsync(1, Seed);
        Assert.IsEmpty(Warnings(host));
    }

    [TestMethod]
    public async Task CommandThatWaitsForTheLockFailsWhenTheDatabaseIsLost()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 1, Seed);
        await host.Brain.UntilStartedAsync(1);
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Stopped));
        var stop = host.StopAsync(id);
        await lastSave.Reached;
        var waiting = host.StopAllAsync();
        Assert.IsFalse(waiting.IsCompleted);
        var recovery = host.Store.HoldRead(SeriesState.Running);

        lastSave.Fail(new DatabaseLostException("planned"));

        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => stop);
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => waiting);
        await recovery.Reached;
        recovery.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Interrupted);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
    }

    [TestMethod]
    public async Task ResultsInMemoryAreLimitedWhileASaveIsHeldBack()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var heldSave = host.Store.HoldSave(save => save.Results > 0);
        var id = await host.StartAsync(episodes: 5_000, Seed, threads: 4);
        await heldSave.Reached;

        // 1,000 are being saved, 1,000 wait, and each thread can have had one more in progress.
        await host.Brain.UntilStartedAsync(2 * SeriesRun.BatchSize);
        Assert.IsLessThanOrEqualTo((2 * SeriesRun.BatchSize) + 4, host.Brain.Started.Count);
        heldSave.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        Assert.AreEqual(SeriesRun.BatchSize, host.Store.Saves.Max(save => save.Results));
        host.AssertResults(id, Enumerable.Range(1, 5_000));
        Assert.HasCount(5_000, host.Brain.Started);
    }

    [TestMethod]
    public async Task RunningTimeIsSavedEveryTenSecondsWithoutAResult()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 1, Seed);

        for (var count = 1; count <= 2; count++)
        {
            await host.Clock.UntilTimerAsync(SeriesRun.SaveInterval);
            host.Clock.Advance(SeriesRun.SaveInterval);
            var expected = count * SeriesRun.SaveInterval;
            await host.Watch.UntilAsync(() => host.Store.Find(id)!.RunningTime == expected, $"{expected} are saved");
        }
    }

    [TestMethod]
    public async Task TimeSpeedAndTimeLeftCountOnlyTheRuns()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 40;
        var id = await host.StartAsync(episodes: 100, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(41);
        var progress = await host.GetAsync(id);
        Assert.IsNull(progress.EpisodesPerSecond);
        Assert.IsNull(progress.SecondsLeft);
        await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
        host.Clock.Advance(TimeSpan.FromSeconds(10));

        // The clock moves only when the worker waits: during an access to the database it would look like a loss. The
        // look at the queue is held until the stop has given its signal, so the worker cannot wait before that signal.
        var look = host.Store.HoldRead(SeriesState.Interrupted);
        await host.StopAsync(id);
        look.Release();
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        host.Clock.Advance(TimeSpan.FromHours(1));
        host.Brain.Holds = key => key.Number > 50;
        await host.ResumeAsync(id);
        await host.Brain.UntilStartedAsync(41 + 11);
        await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
        host.Clock.Advance(TimeSpan.FromSeconds(5));
        await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == 50, "50 results are saved");

        progress = await host.GetAsync(id);
        Assert.AreEqual((15L, 2.0, 25L, 50), (
            progress.RunningSeconds, progress.EpisodesPerSecond!.Value, progress.SecondsLeft!.Value, progress.Left));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true, DisplayName = "The database is lost at the same time")]
    public async Task FaultOfTheWorkerEndsTheSeriesAndNotTheWorker(bool databaseLost)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.SeriesSeed == Seed;
        var id = await host.StartAsync(episodes: 2, Seed, threads: 2);
        await host.Brain.UntilStartedAsync(2);
        var heldSave = host.Store.HoldSave(save => save.Has(SeriesState.Running));
        await host.Clock.UntilTimerAsync(SeriesRun.SaveInterval);
        host.Clock.Advance(SeriesRun.SaveInterval);
        await heldSave.Reached;

        host.Store.Available = !databaseLost;
        heldSave.Fail(new InvalidOperationException("planned fault"));
        if (databaseLost)
        {
            await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
            host.Store.Available = true;
            host.Clock.Advance(SeriesWorker.RetryInterval);
        }

        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        var series = host.Store.Find(id)!;
        Assert.AreEqual(databaseLost ? SeriesState.Interrupted : SeriesState.Failed, series.State);
        Assert.AreEqual(databaseLost ? null : SeriesFailureReason.WorkerFault, series.FailureReason);
        var error = host.Log.Entries.Single(entry => entry.Level == LogLevel.Error);
        Assert.AreEqual("planned fault", error.Exception!.Message);
        if (!databaseLost)
        {
            var next = await host.StartAsync(episodes: 1, OtherSeed);
            await host.Store.UntilStateAsync(next, SeriesState.Completed);
        }
    }

    [TestMethod]
    public async Task FaultWithoutASeriesDoesNotEndTheWorker()
    {
        await using var host = new SeriesTestHost();
        var recovery = host.Store.HoldRead(SeriesState.Running);
        host.StartWorker();
        await recovery.Reached;

        recovery.Fail(new InvalidOperationException("planned fault"));
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        var id = await host.StartAsync(episodes: 1, Seed);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        Assert.HasCount(1, host.Log.Entries.Where(entry => entry.Level == LogLevel.Error));
        Assert.IsEmpty(Warnings(host));
    }

    [TestMethod]
    [DataRow("12", null, 4, 1)]
    [DataRow("0", null, 1, 1)]
    [DataRow("2", null, 2, 0)]
    [DataRow("12", 3, 3, 0)]
    public async Task ThreadsAreBroughtWithinTheLimitsOfTheComputer(
        string setting, int? requested, int used, int warnings)
    {
        await using var host = new SeriesTestHost(processors: 4);
        host.Settings["Series:Threads"] = setting;
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;

        var id = await host.StartAsync(episodes: 10, Seed, requested);
        await host.Brain.UntilStartedAsync(used);

        Assert.AreEqual(used, host.Store.Find(id)!.UsedThreads);
        Assert.HasCount(warnings, Warnings(host));
    }

    private static string[] Warnings(SeriesTestHost host) =>
        [.. host.Log.Entries.Where(entry => entry.Level == LogLevel.Warning).Select(entry => entry.Message)];
}
