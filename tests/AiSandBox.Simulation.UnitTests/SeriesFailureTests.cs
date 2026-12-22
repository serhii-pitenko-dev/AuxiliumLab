using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Failed episodes, the limit of failures, and faults of the worker itself.</summary>
[TestClass]
public sealed class SeriesFailureTests
{
    private const long Seed = 42;
    private const long NextSeed = 43;
    private const string PlannedText = "planned failure with a secret text";

    [TestMethod]
    public async Task FailedEpisodesAreCountedAndLoggedAndTheOthersGoOn()
    {
        int[] failing = [7, 8, 50];
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.OnPlay = key => ThrowWhen(failing.Contains(key.Number));

        var id = await host.StartAsync(episodes: 50, Seed, threads: 4);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, Enumerable.Range(1, 50).Except(failing));
        var progress = await host.GetAsync(id);
        Assert.AreEqual((47, 3, 50, 0), (progress.Won + progress.Lost, progress.Failed, progress.Done, progress.Left));
        Assert.AreEqual(ErrorCodes.Unexpected, progress.LastErrorCode);
        Assert.IsNull(progress.FailureReason);
        var errors = host.Log.Entries.Where(entry => entry.Level == LogLevel.Error).ToArray();
        CollectionAssert.AreEquivalent(failing, errors.Select(entry => (int)entry.Scope["EpisodeNumber"]!).ToArray());
        foreach (var error in errors)
        {
            var number = (int)error.Scope["EpisodeNumber"]!;
            Assert.AreEqual(id, error.Scope["SeriesId"]);
            Assert.AreEqual(PlannedText, error.Exception!.Message);
            Assert.Contains(
                $"Episode {number} of series {id} failed: seed {EpisodeSeed.Derive(Seed, number)}", error.Message);
            Assert.Contains("Episodes = 50", error.Message);
        }
    }

    [TestMethod]
    public async Task LimitOfTenIsExactWhenTwelveThreadsFailAtTheSameMoment()
    {
        for (var round = 0; round < 20; round++)
        {
            await using var host = new SeriesTestHost();
            await host.StartReadyWorkerAsync();
            host.Brain.Holds = key => key.SeriesSeed == Seed;
            var id = await host.StartAsync(episodes: 1_000, Seed, threads: 12);
            var next = await host.StartAsync(episodes: 1, NextSeed);
            await host.Brain.UntilStartedAsync(12);

            Parallel.ForEach(
                host.Brain.Started, key => host.Brain.Fail(key, new InvalidDecisionException(PlannedText)));
            await host.Store.UntilStateAsync(next, SeriesState.Completed);

            var progress = await host.GetAsync(id);
            Assert.AreEqual(
                (SeriesState.Failed, SeriesFailureReason.FailedEpisodesLimitReached, 10, 0, ErrorCodes.InvalidDecision),
                (progress.State, progress.FailureReason, progress.Failed, progress.Won + progress.Lost, progress.LastErrorCode));
            Assert.IsNotNull(progress.Ended);
            Assert.HasCount(10, host.Log.Find(LogLevel.Error, "Episode "));
            var failed = Assert.ContainsSingle(host.Log.Find(LogLevel.Error, $"Series {id} failed"));
            Assert.DoesNotContain(PlannedText, failed.Message);
            Assert.HasCount(11, host.Log.Entries.Where(entry => entry.Level == LogLevel.Error));
            Assert.DoesNotContain(PlannedText, progress.ToString());
        }
    }

    [TestMethod]
    public async Task SeriesWithoutAnyValidResultIsFailedBelowTheLimitToo()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.OnPlay = _ => ThrowWhen(true);

        var id = await host.StartAsync(episodes: 5, Seed, threads: 4);
        await host.Log.UntilAsync(LogLevel.Error, $"Series {id} failed");

        var progress = await host.GetAsync(id);
        Assert.AreEqual(
            (SeriesState.Failed, SeriesFailureReason.NoValidResult, 5, 0, ErrorCodes.Unexpected),
            (progress.State, progress.FailureReason, progress.Failed, progress.Left, progress.LastErrorCode));
        Assert.HasCount(6, host.Log.Entries.Where(entry => entry.Level == LogLevel.Error));
    }

    [TestMethod]
    public async Task ResumeRunsTheFailedEpisodesAgain()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.OnPlay = key => ThrowWhen(key.Number is 2 or 4 or 6);
        host.Brain.Holds = key => key.Number > 8;
        var id = await host.StartAsync(episodes: 10, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(9);
        await host.StopAsync(id);
        var stopped = host.Store.Find(id)!;
        Assert.AreEqual((3, ErrorCodes.Unexpected), (stopped.Failed, stopped.LastErrorCode));

        host.Brain.Holds = _ => true;
        host.Brain.OnPlay = _ => { };
        await host.ResumeAsync(id);
        var resumed = await host.GetAsync(id);
        Assert.AreEqual((0, null), (resumed.Failed, resumed.LastErrorCode));
        await host.Brain.UntilStartedAsync(10);
        host.Brain.Holds = _ => false;
        host.Brain.Finish(new EpisodeKey(Seed, 2));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, Enumerable.Range(1, 10));
        Assert.AreEqual(0, host.Store.Find(id)!.Failed);
        Assert.AreSequenceEqual([2, 4, 6, 9, 10], host.Brain.Started.Skip(9).Select(key => key.Number));
    }

    [TestMethod]
    public async Task LastEpisodeThatFailsAfterAResumeDoesNotFailTheSeries()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number == 50;
        var id = await host.StartAsync(episodes: 50, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(50);
        await host.StopAsync(id);
        host.AssertResults(id, Enumerable.Range(1, 49));

        host.Brain.Holds = _ => false;
        host.Brain.OnPlay = _ => ThrowWhen(true);
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        Assert.AreEqual(1, host.Store.Find(id)!.Failed);
        host.AssertResults(id, Enumerable.Range(1, 49));
    }

    /// <summary>Losing is a valid result: the brain loses every third episode, and the others fail here.</summary>
    [TestMethod]
    public async Task SeriesWithoutAWonEpisodeIsCompleted()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.OnPlay = key => ThrowWhen(key.Number % 3 != 0);

        var id = await host.StartAsync(episodes: 9, Seed, threads: 1);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        host.AssertResults(id, [3, 6, 9]);
        var series = host.Store.Find(id)!;
        Assert.AreEqual((0, 3, 6), (series.Won, series.Lost, series.Failed));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true, DisplayName = "The database is lost at the same time")]
    public async Task FaultOutsideOfAnEpisodeFailsTheSeriesAndTheQueueGoesOn(bool databaseLost)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.SeriesSeed == Seed && key.Number > 2;
        var id = await host.StartAsync(episodes: 6, Seed, threads: 2);
        var next = await host.StartAsync(episodes: 1, NextSeed);
        await host.Brain.UntilStartedAsync(4);
        var save = host.Store.HoldSave(item => item.Results > 0);
        await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
        host.Clock.Advance(SeriesRun.OutcomeLimit);
        await save.Reached;

        host.Store.Available = !databaseLost;
        save.Fail(new InvalidOperationException(PlannedText));
        if (databaseLost)
        {
            await host.Clock.UntilTimerAsync(SeriesWorker.RetryInterval);
            host.Store.Available = true;
            host.Clock.Advance(SeriesWorker.RetryInterval);
            await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
            Assert.AreEqual(SeriesState.Interrupted, host.Store.Find(id)!.State);
            Assert.AreEqual(SeriesState.Queued, host.Store.Find(next)!.State);
            Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "is lost"));
            return;
        }

        await host.Store.UntilStateAsync(next, SeriesState.Completed);
        var progress = await host.GetAsync(id);
        Assert.AreEqual((SeriesState.Failed, SeriesFailureReason.WorkerFault), (progress.State, progress.FailureReason));
        Assert.DoesNotContain(PlannedText, progress.ToString());
        var error = Assert.ContainsSingle(host.Log.Entries.Where(entry => entry.Level == LogLevel.Error));
        Assert.AreEqual(PlannedText, error.Exception!.Message);
    }

    private static void ThrowWhen(bool condition)
    {
        if (condition)
        {
            throw new InvalidOperationException(PlannedText);
        }
    }
}
