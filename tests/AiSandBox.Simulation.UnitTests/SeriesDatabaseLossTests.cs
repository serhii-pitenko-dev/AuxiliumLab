using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Transactions whose answer is lost or comes late, and what the program makes of the saved state.</summary>
[TestClass]
public sealed class SeriesDatabaseLossTests
{
    private const long Seed = 42;

    [TestMethod]
    public async Task LossDuringARunWithFailuresInterruptsAndAResumeCompletes()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.OnPlay = key =>
        {
            if (key.Number <= 2)
            {
                throw new InvalidOperationException("planned failure");
            }
        };
        host.Brain.Holds = key => key.Number > 6;
        var id = await host.StartAsync(episodes: 10, Seed, threads: 2);
        await host.Brain.UntilStartedAsync(8);
        await PassOutcomeLimitAsync(host);
        await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == 4, "the first outcomes are saved");

        // One more result that is not saved any more.
        host.Brain.Finish(new EpisodeKey(Seed, 7));
        await host.Brain.UntilStartedAsync(9);
        host.Store.Available = false;
        await PassOutcomeLimitAsync(host);
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        host.Store.Available = true;
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        host.AssertResults(id, [3, 4, 5, 6]);
        var series = host.Store.Find(id)!;
        Assert.AreEqual(
            (SeriesState.Interrupted, 4, 2, null),
            (series.State, series.Won + series.Lost, series.Failed, series.FailureReason));
        Assert.HasCount(2, host.Log.Entries.Where(entry => entry.Level == LogLevel.Error));

        host.Brain.Holds = _ => false;
        host.Brain.OnPlay = _ => { };
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        host.AssertResults(id, Enumerable.Range(1, 10));
        Assert.AreEqual(0, host.Store.Find(id)!.Failed);
    }

    /// <summary>Given up after 30 seconds, but committed before the recovery reads.</summary>
    [TestMethod]
    [DataRow(false, SeriesState.Interrupted)]
    [DataRow(true, SeriesState.Completed)]
    public async Task SaveThatIsCommittedBeforeTheRecoveryCounts(bool lastSave, SeriesState expected)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > 3;
        var held = host.Store.HoldSave(save => save.Results > 0);
        var id = await host.StartAsync(episodes: lastSave ? 3 : 5, Seed, threads: 1);
        if (!lastSave)
        {
            await host.Brain.UntilStartedAsync(4);
            await PassOutcomeLimitAsync(host);
        }

        await held.Reached;
        var recovery = host.Store.HoldRead(SeriesState.Running);
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await recovery.Reached;

        held.Release();
        await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == 3, "the late save is committed");
        recovery.Release();
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        Assert.AreEqual(expected, host.Store.Find(id)!.State);
        host.AssertResults(id, [1, 2, 3]);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "database is back"));
    }

    /// <summary>The caller cannot know it, but the series is in the list and runs.</summary>
    [TestMethod]
    public async Task StartThatIsSavedButReportedAsLostRunsAfterTheRecovery()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var save = host.Store.HoldSave(item => item.Has(SeriesState.Queued));
        var start = host.StartAsync(episodes: 2, Seed);
        await save.Reached;

        save.SaveThenFail(new DatabaseLostException("planned"));

        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => start);
        await host.Store.UntilStateAsync(1, SeriesState.Completed);
        host.AssertResults(1, [1, 2]);
    }

    [TestMethod]
    public async Task StartThatIsCommittedLateRunsWithoutAnotherCommand()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var save = host.Store.HoldSave(item => item.Has(SeriesState.Queued));
        var start = host.StartAsync(episodes: 2, Seed);
        await save.Reached;
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => start);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        save.Release();
        await host.Watch.UntilAsync(() => host.Store.Find(1) is not null, "the late start is committed");
        host.Clock.Advance(SeriesWorker.IdleInterval);

        await host.Store.UntilStateAsync(1, SeriesState.Completed);
        host.AssertResults(1, [1, 2]);
    }

    [TestMethod]
    [DataRow("stop")]
    [DataRow("stop all")]
    [DataRow("cancel")]
    public async Task CommandThatIsSavedButReportedAsLostHasHappened(string command)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 2, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(1);
        var save = host.Store.HoldSave(item => item.Has(SeriesState.Stopped) || item.Removed.Count > 0);

        var task = command switch
        {
            "stop" => host.StopAsync(id),
            "stop all" => host.StopAllAsync(),
            _ => host.CancelAsync(id),
        };
        await save.Reached;
        save.SaveThenFail(new DatabaseLostException("planned"));

        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => task);

        // Not the timer of the worker: it can also wait for a moment before the recovery, until the command signals.
        await host.Log.UntilAsync(LogLevel.Warning, "database is back");
        Assert.AreEqual(command == "cancel" ? null : SeriesState.Stopped, host.Store.Find(id)?.State);
        Assert.HasCount(1, host.Brain.Started);

        // Commands are accepted again.
        host.Brain.Holds = _ => false;
        var next = await host.StartAsync(episodes: 1, Seed + 1);
        await host.Store.UntilStateAsync(next, SeriesState.Completed);
    }

    /// <summary>A database that can be read but not written, for example a read-only one.</summary>
    [TestMethod]
    public async Task StartOfASeriesThatCannotBeSavedIsTriedEveryFiveSecondsAndReportedOnce()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var tries = new List<DateTimeOffset>();
        host.Store.RejectsSave = save =>
        {
            if (!save.Has(SeriesState.Running))
            {
                return false;
            }

            tries.Add(host.Clock.GetUtcNow());
            return true;
        };
        var firstTry = host.Clock.GetUtcNow();
        var id = await host.StartAsync(episodes: 2, Seed);
        for (var count = 1; count <= 3; count++)
        {
            await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
            host.Clock.Advance(SeriesWorker.RetryInterval);
        }

        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        Assert.AreSequenceEqual(
            Enumerable.Range(0, 4).Select(count => firstTry + (count * SeriesWorker.RetryInterval)), tries);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
        Assert.IsEmpty(host.Log.Find(LogLevel.Warning, "database is back"));

        host.Store.RejectsSave = _ => false;
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, [1, 2]);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "database is back"));
    }

    [TestMethod]
    [DataRow(null, true)]
    [DataRow(1, false, DisplayName = "The series has its own number of threads")]
    public async Task WrongSettingsAreReportedOnceWhenTheStartIsSaved(int? threads, bool threadsReported)
    {
        await using var host = new SeriesTestHost();
        host.Settings["Series:FailedEpisodesLimit"] = "0";
        host.Settings["Series:Threads"] = "many";
        await host.StartReadyWorkerAsync();
        host.Store.RejectsSave = save => save.Has(SeriesState.Running);
        var id = await host.StartAsync(episodes: 2, Seed, threads);
        for (var count = 1; count <= 3; count++)
        {
            await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
            host.Clock.Advance(SeriesWorker.RetryInterval);
        }

        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        Assert.IsEmpty(host.Log.Find(LogLevel.Warning, "Setting "));

        host.Store.RejectsSave = _ => false;
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        // The worker has looked at the empty queue again.
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        string[] expected = threadsReported
            ?
            [
                "Setting Series:Threads is many, which is not a whole number; 12 is used",
                "Setting Series:FailedEpisodesLimit is 0, which is too low; 1 is used",
            ]
            : ["Setting Series:FailedEpisodesLimit is 0, which is too low; 1 is used"];
        Assert.AreSequenceEqual(
            expected, host.Log.Find(LogLevel.Warning, "Setting ").Select(entry => entry.Message));
    }

    /// <summary>The series is saved as running but has no run. Commands wait for the recovery, which comes after the pause.</summary>
    [TestMethod]
    public async Task StartThatIsSavedButReportedAsLostIsInterruptedAfterThePause()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var save = host.Store.HoldSave(item => item.Has(SeriesState.Running));
        var id = await host.StartAsync(episodes: 2, Seed);
        await save.Reached;
        save.SaveThenFail(new DatabaseLostException("planned"));
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.CancelAsync(id));
        Assert.AreEqual(SeriesState.Running, host.Store.Find(id)!.State);
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        Assert.AreEqual(SeriesState.Interrupted, host.Store.Find(id)!.State);
        Assert.IsEmpty(host.Brain.Started);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "database is back"));

        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        host.AssertResults(id, [1, 2]);
    }

    [TestMethod]
    public async Task ShutdownEndsThePauseAndTheNextStartRunsTheSeries()
    {
        await using var before = new SeriesTestHost();
        await before.StartReadyWorkerAsync();
        before.Store.RejectsSave = save => save.Has(SeriesState.Running);
        var id = await before.StartAsync(episodes: 2, Seed);
        await before.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);

        // The clock stands still.
        await before.StopWorkerAsync();
        Assert.AreEqual(SeriesState.Queued, before.Store.Find(id)!.State);

        before.Store.RejectsSave = _ => false;
        await using var host = new SeriesTestHost(before: before);
        host.Brain.Know(Seed, 2);
        host.StartWorker();
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        host.AssertResults(id, [1, 2]);
    }

    /// <summary>The user can try again at once. The database can be read, so the loss ends after every try.</summary>
    [TestMethod]
    public async Task EveryCommandThatCannotBeSavedIsALossOfItsOwn()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Store.RejectsSave = _ => true;
        for (var count = 1; count <= 3; count++)
        {
            // The clock moves, so that the timer below is a new one: the worker has recovered and looked for a series.
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => host.StartAsync(episodes: 1, Seed));
            await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
            AssertLossesThatHaveEnded(host, count);
        }

        host.Store.RejectsSave = _ => false;
        var id = await host.StartAsync(episodes: 1, Seed);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertLossesThatHaveEnded(host, 3);
    }

    [TestMethod]
    public async Task LossWhileNothingRunsIsReportedAlsoAfterACommandThatCouldNotBeSaved()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Store.RejectsSave = _ => true;
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => host.StartAsync(episodes: 1, Seed));
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        host.Store.RejectsSave = _ => false;

        // No command: the worker notices it when it looks by itself.
        host.Store.Available = false;
        host.Clock.Advance(SeriesWorker.IdleInterval);
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
        host.Store.Available = true;
        host.Clock.Advance(SeriesWorker.RetryInterval);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        AssertLossesThatHaveEnded(host, 2);
    }

    [TestMethod]
    public async Task LossNoticedByACommandEndsAlsoWithoutASeriesToStart()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Store.Available = false;
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StartAsync(episodes: 1, Seed));
        await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);

        host.Store.Available = true;
        host.Clock.Advance(SeriesWorker.RetryInterval);

        await host.Log.UntilAsync(LogLevel.Warning, "database is back");
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
    }

    /// <summary>The warnings are pairs: lost, then back.</summary>
    private static void AssertLossesThatHaveEnded(SeriesTestHost host, int count) => Assert.AreSequenceEqual(
        Enumerable.Range(0, 2 * count).Select(index => index % 2 == 0
            ? "The database is lost: planned. No series runs until it is back"
            : "The database is back"),
        host.Log.Entries.Where(entry => entry.Level == LogLevel.Warning).Select(entry => entry.Message));

    private static async Task PassOutcomeLimitAsync(SeriesTestHost host)
    {
        await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
        host.Clock.Advance(SeriesRun.OutcomeLimit);
    }
}
