using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>When results are saved, how many wait, and the last transaction of a run against a stop and a shutdown.</summary>
[TestClass]
public sealed class SeriesSavingTests
{
    private const long Seed = 42;
    private static readonly TimeSpan HalfLimit = SeriesRun.OutcomeLimit / 2;

    [TestMethod]
    public async Task SaveStartsOneSecondAfterTheOldestWaitingResult()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;

        // With one thread the start of the next episode shows that the result before it waits.
        var id = await host.StartAsync(episodes: 20, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(1);
        for (var first = 1; first <= 5; first += 2)
        {
            await FinishAsync(first);
            await host.Clock.UntilTimerAsync(SeriesRun.OutcomeLimit);
            host.Clock.Advance(HalfLimit);
            await FinishAsync(first + 1);

            // The newer result does not move the time.
            await host.Clock.UntilTimerAsync(HalfLimit);
            Assert.HasCount(first - 1, host.Store.GetResults(id));
            host.Clock.Advance(HalfLimit);
            await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == first + 1, "both results are saved");
        }

        async Task FinishAsync(int number)
        {
            host.Brain.Finish(new EpisodeKey(Seed, number));
            await host.Brain.UntilStartedAsync(number + 1);
        }
    }

    [TestMethod]
    public async Task ThousandWaitingResultsAreSavedAtOnce()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number > SeriesRun.BatchSize;

        // The clock does not move.
        var id = await host.StartAsync(episodes: 2_000, Seed, threads: 4);
        await host.Watch.UntilAsync(
            () => host.Store.GetResults(id).Count == SeriesRun.BatchSize, "the first batch is saved");

        Assert.AreEqual(SeriesState.Running, host.Store.Find(id)!.State);
    }

    [TestMethod]
    public async Task NoEpisodeStartsWhileASaveIsHeldBackAndAThousandWait()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var heldSave = host.Store.HoldSave(save => save.Results > 0);
        var id = await host.StartAsync(episodes: 5_000, Seed, threads: 4);
        await heldSave.Reached;
        await host.Brain.UntilStartedAsync(2 * SeriesRun.BatchSize);

        // Gives the loops many chances to start one more.
        for (var chance = 0; chance < 20_000; chance++)
        {
            await Task.Yield();
        }

        Assert.IsLessThanOrEqualTo((2 * SeriesRun.BatchSize) + 4, host.Brain.Started.Count);
        heldSave.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        host.AssertResults(id, Enumerable.Range(1, 5_000));
        Assert.HasCount(5_000, host.Brain.Started);
    }

    [TestMethod]
    public async Task SpeedAndTimeLeftAreEmptyUntilAnEpisodeHasEnded()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 1, Seed);
        await RunForTheSaveIntervalAsync(host, id);

        var progress = await host.GetAsync(id);

        Assert.AreEqual((10L, null, null), (progress.RunningSeconds, progress.EpisodesPerSecond, progress.SecondsLeft));
    }

    [TestMethod]
    public async Task RunningTimeAfterACrashIsTheLastSavedOne()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 1, Seed);
        await RunForTheSaveIntervalAsync(host, id);
        await host.Clock.UntilTimerAsync(SeriesRun.SaveInterval);
        host.Clock.Advance(TimeSpan.FromSeconds(7));

        // A crash: this program saves nothing any more.
        host.Store.Available = false;
        await host.StopWorkerAsync();
        host.Store.Available = true;
        host.Clock.Advance(TimeSpan.FromHours(1));
        await using var next = new SeriesTestHost(before: host);
        next.Brain.Know(Seed, 1);
        next.Brain.Holds = _ => true;
        await next.StartReadyWorkerAsync();
        var interrupted = await next.GetAsync(id);
        Assert.AreEqual((SeriesState.Interrupted, 10L), (interrupted.State, interrupted.RunningSeconds));

        await next.ResumeAsync(id);
        await next.Brain.UntilStartedAsync(1);
        await next.Clock.UntilTimerAsync(SeriesRun.SaveInterval);
        next.Clock.Advance(TimeSpan.FromSeconds(3));
        await next.StopAsync(id);
        Assert.AreEqual(13L, (await next.GetAsync(id)).RunningSeconds);
    }

    /// <summary>
    /// The end of the last episode against a stop and a shutdown. Held back in a log line, which is written between the
    /// last step and the moment when the run gets the outcome, or right after a failure was counted.
    /// </summary>
    [TestMethod]
    [DataRow("Step 1 ", false, false, DisplayName = "Last step applied, stop")]
    [DataRow("Step 1 ", false, true, DisplayName = "Last step applied, shutdown")]
    [DataRow("Episode failed", true, false, DisplayName = "Just failed, stop")]
    [DataRow("Episode failed", true, true, DisplayName = "Just failed, shutdown")]
    [DataRow("Episode 3 of series", true, false, DisplayName = "Failure counted, stop")]
    [DataRow("Episode 3 of series", true, true, DisplayName = "Failure counted, shutdown")]
    public async Task OutcomeOfTheLastEpisodeCountsMoreThanTheRequest(string heldLine, bool fails, bool shutdown)
    {
        using var gate = new ThreadGate();
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Log.OnEntry = entry =>
        {
            if (entry.Message.StartsWith(heldLine, StringComparison.Ordinal)
                && Equals(entry.Scope.GetValueOrDefault("EpisodeNumber"), 3))
            {
                gate.Pass();
            }
        };
        host.Brain.OnPlay = key =>
        {
            if (fails && key.Number == 3)
            {
                throw new InvalidOperationException("planned failure");
            }
        };
        var id = await host.StartAsync(episodes: 3, Seed, threads: 1);
        await gate.Reached;

        if (shutdown)
        {
            await host.RequestShutdownAsync();
            gate.Open();
            await host.StopWorkerAsync();
        }
        else
        {
            // Nobody has the lock, so the run has got the request when the call returns.
            var stop = host.StopAsync(id);
            Assert.IsFalse(stop.IsCompleted);
            gate.Open();
            await Assert.ThrowsExactlyAsync<SeriesStateException>(() => stop);
        }

        await AssertEndAsync(host, id, SeriesState.Completed, fails ? [1, 2] : [1, 2, 3], shutdown);
        Assert.AreEqual(fails ? 1 : 0, host.Store.Find(id)!.Failed);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RequestBeforeTheLastStepLeavesTheEpisodeMissing(bool shutdown)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.Number == 3;
        var id = await host.StartAsync(episodes: 3, Seed, threads: 1);
        await host.Brain.UntilStartedAsync(3);

        await (shutdown ? host.StopWorkerAsync() : host.StopAsync(id));

        await AssertEndAsync(host, id, shutdown ? SeriesState.Interrupted : SeriesState.Stopped, [1, 2], shutdown);
    }

    [TestMethod]
    public async Task ShutdownDuringTheLastSaveLeavesTheSeriesCompleted()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Completed));
        var id = await host.StartAsync(episodes: 3, Seed);
        await lastSave.Reached;

        await host.RequestShutdownAsync();
        lastSave.Release();
        await host.StopWorkerAsync();

        await AssertEndAsync(host, id, SeriesState.Completed, [1, 2, 3], shutdown: true);
    }

    private static async Task RunForTheSaveIntervalAsync(SeriesTestHost host, long id)
    {
        await host.Clock.UntilTimerAsync(SeriesRun.SaveInterval);
        host.Clock.Advance(SeriesRun.SaveInterval);
        await host.Watch.UntilAsync(
            () => host.Store.Find(id)!.RunningTime == SeriesRun.SaveInterval, "the running time is saved");
    }

    /// <summary>After a shutdown: also what the next start makes of it.</summary>
    private static async Task AssertEndAsync(
        SeriesTestHost host, long id, SeriesState expected, int[] results, bool shutdown)
    {
        if (shutdown)
        {
            await using var next = new SeriesTestHost(before: host);
            await next.StartReadyWorkerAsync();
            Assert.HasCount(
                expected == SeriesState.Interrupted ? 1 : 0, next.Log.Find(LogLevel.Warning, "interrupted"));
        }

        Assert.AreEqual(expected, host.Store.Find(id)!.State);
        host.AssertResults(id, results);
    }
}
