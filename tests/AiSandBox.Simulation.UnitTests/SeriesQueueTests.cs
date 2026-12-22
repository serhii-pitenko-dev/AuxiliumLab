using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The order of the queue, and commands against the worker and against each other.</summary>
[TestClass]
public sealed class SeriesQueueTests
{
    private const long SeedA = 100;
    private const long SeedB = 200;
    private const long SeedC = 300;

    [TestMethod]
    public async Task SeriesRunOneAfterAnotherInTheOrderOfTheirStart()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var a = await host.StartAsync(episodes: 1, SeedA);
        await host.Brain.UntilStartedAsync(1);
        var b = await host.StartAsync(episodes: 1, SeedB);
        var c = await host.StartAsync(episodes: 1, SeedC);
        AssertStates(host, (a, SeriesState.Running), (b, SeriesState.Queued), (c, SeriesState.Queued));

        host.Brain.Finish(new EpisodeKey(SeedA, 1));
        await host.Brain.UntilStartedAsync(2);
        AssertStates(host, (a, SeriesState.Completed), (b, SeriesState.Running), (c, SeriesState.Queued));

        host.Brain.Finish(new EpisodeKey(SeedB, 1));
        await host.Brain.UntilStartedAsync(3);
        AssertStates(host, (a, SeriesState.Completed), (b, SeriesState.Completed), (c, SeriesState.Running));
        CollectionAssert.AreEqual(new[] { SeedA, SeedB, SeedC }, StartedSeries(host));
    }

    [TestMethod]
    public async Task ResumedSeriesGoesBehindNewerOnesAndRunsOnlyTheMissingEpisodes()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.SeriesSeed != SeedA || key.Number > 3;
        var a = await host.StartAsync(episodes: 6, SeedA, threads: 2);
        var b = await host.StartAsync(episodes: 1, SeedB);
        await host.Brain.UntilStartedAsync(5);

        await host.StopAsync(a);
        host.AssertResults(a, [1, 2, 3]);

        // The next series starts by itself.
        await host.Brain.UntilStartedAsync(6);
        var c = await host.StartAsync(episodes: 1, SeedC);
        await host.ResumeAsync(a);
        AssertStates(host, (a, SeriesState.Queued), (b, SeriesState.Running), (c, SeriesState.Queued));

        host.Brain.Holds = _ => false;
        host.Brain.Finish(new EpisodeKey(SeedB, 1));
        await host.Store.UntilStateAsync(a, SeriesState.Completed);

        CollectionAssert.AreEqual(new[] { SeedA, SeedB, SeedC, SeedA }, StartedSeries(host));
        CollectionAssert.AreEquivalent(
            Enumerable.Range(4, 3).ToArray(), host.Brain.Started.Skip(7).Select(key => key.Number).ToArray());

        // The same as the results of a series that ran through.
        host.AssertResults(a, Enumerable.Range(1, 6));
    }

    /// <summary>How the user lets the queue go on after an interruption.</summary>
    [TestMethod]
    [DataRow("resume")]
    [DataRow("stop")]
    [DataRow("cancel")]
    public async Task InterruptedSeriesHoldsTheQueueUntilTheUserDecides(string decision)
    {
        await using var before = new SeriesTestHost();
        await before.StartReadyWorkerAsync();
        before.Brain.Holds = key => key.Number > 4;
        var first = await before.StartAsync(episodes: 10, SeedA, threads: 4);
        var second = await before.StartAsync(episodes: 1, SeedB);
        await before.Brain.UntilStartedAsync(8);
        await before.StopWorkerAsync();
        AssertStates(before, (first, SeriesState.Running), (second, SeriesState.Queued));

        await using var host = new SeriesTestHost(before: before);
        host.Brain.Know(SeedA, 10);
        host.Brain.Know(SeedB, 1);
        await host.StartReadyWorkerAsync();

        // The clock moves, so that the timer below is a new one: the worker has looked at the queue after the start.
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var third = await host.StartAsync(episodes: 1, SeedC);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        AssertStates(
            host, (first, SeriesState.Interrupted), (second, SeriesState.Queued), (third, SeriesState.Queued));
        Assert.IsEmpty(host.Brain.Started);

        switch (decision)
        {
            case "resume":
                host.Brain.Holds = key => key.SeriesSeed == SeedA;
                await host.ResumeAsync(first, threads: 2);
                await host.Brain.UntilStartedAsync(2);
                Assert.AreEqual(2, host.Store.Find(first)!.UsedThreads);
                host.Brain.Holds = _ => false;
                host.Brain.Finish(host.Brain.Started[0]);
                host.Brain.Finish(host.Brain.Started[1]);
                break;
            case "stop":
                await host.StopAsync(first);
                break;
            default:
                await host.CancelAsync(first);
                break;
        }

        await host.Store.UntilStateAsync(third, SeriesState.Completed);
        Assert.AreEqual(SeriesState.Completed, host.Store.Find(second)!.State);
        if (decision == "resume")
        {
            CollectionAssert.AreEqual(new[] { SeedA, SeedB, SeedC }, StartedSeries(host));
            CollectionAssert.AreEquivalent(
                Enumerable.Range(5, 6).ToArray(), host.Brain.Started.Take(6).Select(key => key.Number).ToArray());
            host.AssertResults(first, Enumerable.Range(1, 10));
        }
        else
        {
            CollectionAssert.AreEqual(new[] { SeedB, SeedC }, StartedSeries(host));
            Assert.AreEqual(decision == "stop" ? SeriesState.Stopped : null, host.Store.Find(first)?.State);
        }
    }

    [TestMethod]
    public async Task QueuedSeriesRunAfterAStartOfHost()
    {
        await using var host = new SeriesTestHost();
        await AddQueuedAsync(host, SeedA, position: 1);
        await AddQueuedAsync(host, SeedB, position: 2);

        host.StartWorker();
        await host.Store.UntilStateAsync(2, SeriesState.Completed);

        AssertStates(host, (1, SeriesState.Completed), (2, SeriesState.Completed));
        CollectionAssert.AreEqual(new[] { SeedA, SeedB }, StartedSeries(host));
    }

    [TestMethod]
    public async Task StopAllStopsAnInterruptedSeriesAndTheQueueBehindIt()
    {
        await using var before = new SeriesTestHost();
        await before.StartReadyWorkerAsync();
        var completed = await before.StartAsync(episodes: 1, SeedC);
        await before.Store.UntilStateAsync(completed, SeriesState.Completed);
        var ended = before.Store.Find(completed)!.Ended;
        before.Brain.Holds = key => key.Number > 1;
        var first = await before.StartAsync(episodes: 3, SeedA, threads: 1);
        var second = await before.StartAsync(episodes: 1, SeedB);
        await before.Brain.UntilStartedAsync(3);
        await before.StopWorkerAsync();
        await using var host = new SeriesTestHost(before: before);
        host.Brain.Know(SeedA, 3);
        host.Brain.Know(SeedB, 1);
        await host.StartReadyWorkerAsync();

        await host.StopAllAsync();

        AssertStates(
            host, (first, SeriesState.Stopped), (second, SeriesState.Stopped), (completed, SeriesState.Completed));
        host.AssertResults(first, [1]);
        host.AssertResults(completed, [1]);
        Assert.AreEqual(ended, host.Store.Find(completed)!.Ended);
        Assert.IsEmpty(host.Brain.Started);

        // A series started afterwards runs; the stopped ones run in the order in which they are resumed.
        var next = await host.StartAsync(episodes: 1, SeedC + 1);
        await host.Store.UntilStateAsync(next, SeriesState.Completed);
        host.Brain.Holds = _ => true;
        await host.ResumeAsync(second);
        await host.ResumeAsync(first, threads: 1);
        await host.Brain.UntilStartedAsync(2);
        AssertStates(host, (second, SeriesState.Running), (first, SeriesState.Queued));
        host.Brain.Holds = _ => false;
        host.Brain.Finish(new EpisodeKey(SeedB, 1));
        await host.Store.UntilStateAsync(first, SeriesState.Completed);
        CollectionAssert.AreEqual(new[] { SeedC + 1, SeedB, SeedA }, StartedSeries(host));
    }

    [TestMethod]
    public async Task ResumeDuringAStopAllTakesEffectAfterIt()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var stopped = await host.StartAsync(episodes: 1, SeedA);
        await host.Brain.UntilStartedAsync(1);
        await host.StopAsync(stopped);
        var running = await host.StartAsync(episodes: 1, SeedB);
        var queued = await host.StartAsync(episodes: 1, SeedC);
        await host.Brain.UntilStartedAsync(2);
        var lastSave = host.Store.HoldSave(save => save.Has(SeriesState.Stopped));

        var stopAll = host.StopAllAsync();
        await lastSave.Reached;
        var resume = host.ResumeAsync(stopped);
        Assert.IsFalse(resume.IsCompleted);
        AssertStates(host, (stopped, SeriesState.Stopped), (running, SeriesState.Running), (queued, SeriesState.Queued));
        lastSave.Release();
        await stopAll;
        await resume;

        // Not stopped by the stop all, and the only one that runs.
        await host.Brain.UntilStartedAsync(3);
        AssertStates(host, (stopped, SeriesState.Running), (running, SeriesState.Stopped), (queued, SeriesState.Stopped));
        CollectionAssert.AreEqual(new[] { SeedA, SeedB, SeedA }, StartedSeries(host));
    }

    /// <summary>Exactly one of two equal commands has happened, whatever the state is.</summary>
    [TestMethod]
    [DataRow("stop")]
    [DataRow("resume")]
    [DataRow("cancel")]
    public async Task OneOfTwoEqualCommandsAtTheSameTimeWins(string command)
    {
        for (var round = 0; round < 20; round++)
        {
            await using var host = new SeriesTestHost();
            await host.StartReadyWorkerAsync();
            host.Brain.Holds = _ => true;
            var id = await host.StartAsync(episodes: 1, SeedA);
            await host.Brain.UntilStartedAsync(1);
            if (command == "resume")
            {
                await host.StopAsync(id);
            }

            var failures = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                try
                {
                    await (command switch
                    {
                        "stop" => host.StopAsync(id),
                        "resume" => host.ResumeAsync(id),
                        _ => host.CancelAsync(id),
                    });
                    return null;
                }
                catch (Exception exception) when (exception is SeriesStateException or SeriesNotFoundException)
                {
                    return exception.GetType();
                }
            })));

            var failure = Assert.ContainsSingle(failures.Where(type => type is not null));
            Assert.AreEqual(command == "cancel" ? typeof(SeriesNotFoundException) : typeof(SeriesStateException), failure);
        }
    }

    /// <summary>A stop or a cancel at any moment of a series that ends by itself.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task CommandAgainstTheNaturalEndLeavesOneConsistentState(bool cancel)
    {
        for (var round = 0; round < 100; round++)
        {
            await using var host = new SeriesTestHost();
            await host.StartReadyWorkerAsync();
            var commandStart = round * 3;
            var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            host.Brain.OnPlay = key =>
            {
                if (key.SeriesSeed == SeedA && key.Number == commandStart)
                {
                    reached.SetResult();
                }
            };
            if (commandStart == 0)
            {
                reached.SetResult();
            }

            var id = await host.StartAsync(episodes: 300, SeedA, threads: 4);
            var next = await host.StartAsync(episodes: 1, SeedB);
            await reached.Task.WaitAsync(StateWatch.HangLimit);
            var conflict = false;
            try
            {
                await (cancel ? host.CancelAsync(id) : host.StopAsync(id));
            }
            catch (SeriesStateException) when (!cancel)
            {
                conflict = true;
            }

            var savesOfTheSeries = host.Store.Saves.Count(save => save.Series.Any(series => series.Id == id));
            await host.Store.UntilStateAsync(next, SeriesState.Completed);
            Assert.AreEqual(
                savesOfTheSeries,
                host.Store.Saves.Count(save => save.Series.Any(series => series.Id == id)),
                "Nothing is saved after the answer.");
            var series = host.Store.Find(id);
            var results = host.Store.GetResults(id);
            if (cancel)
            {
                Assert.IsNull(series);
                Assert.IsEmpty(results);
                continue;
            }

            Assert.AreEqual(conflict ? SeriesState.Completed : SeriesState.Stopped, series!.State);
            Assert.HasCount(series.Won + series.Lost, results);
            Assert.AreEqual(conflict, results.Count == 300);
        }
    }

    [TestMethod]
    public async Task SeriesStartedAtTheSameTimeHaveTheirOwnPlaces()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.SeriesSeed == SeedA;
        await host.StartAsync(episodes: 1, SeedA);
        await host.Brain.UntilStartedAsync(1);

        var ids = await Task.WhenAll(Enumerable.Range(1, 20).Select(
            number => Task.Run(() => host.StartAsync(episodes: 1, SeedB + number))));

        Assert.HasCount(20, ids.Select(id => host.Store.Find(id)!.QueuePosition).ToHashSet());
        host.Brain.Finish(new EpisodeKey(SeedA, 1));
        foreach (var id in ids)
        {
            await host.Store.UntilStateAsync(id, SeriesState.Completed);
        }

        CollectionAssert.AreEqual(
            ids.OrderBy(id => host.Store.Find(id)!.QueuePosition).Select(id => host.Store.Find(id)!.Seed).ToArray(),
            StartedSeries(host).Skip(1).ToArray());
    }

    /// <summary>All commands, also those that need no change of the database.</summary>
    [TestMethod]
    public async Task CommandsBeforeTheRecoveryChangeNothing()
    {
        await using var host = new SeriesTestHost();
        await AddQueuedAsync(host, SeedA, position: 1);
        var saves = host.Store.Saves.Count;
        var recovery = host.Store.HoldRead(SeriesState.Running);
        host.StartWorker();
        await recovery.Reached;

        Func<Task>[] commands =
        [
            () => host.StartAsync(1, SeedB), () => host.StopAsync(1), () => host.StopAllAsync(),
            () => host.ResumeAsync(1), () => host.CancelAsync(1),
        ];
        foreach (var command in commands)
        {
            await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(command);
        }

        Assert.AreEqual(SeriesState.Queued, (await host.GetAsync(1)).State);
        Assert.HasCount(saves, host.Store.Saves);
        recovery.Release();
        await host.Store.UntilStateAsync(1, SeriesState.Completed);
    }

    private static async Task AddQueuedAsync(SeriesTestHost host, long seed, long position)
    {
        host.Brain.Know(seed, 1);
        await using var unitOfWork = host.Store.Create();
        unitOfWork.Add(Series.Create(
            new SeriesSettings { Episodes = 1, Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 },
            readyMap: null, recording: null, seed, threads: null, new ProcessorCount(12), position, host.Clock.GetUtcNow()));
        await unitOfWork.SaveAsync(CancellationToken.None);
    }

    private static void AssertStates(SeriesTestHost host, params (long Id, SeriesState State)[] expected) =>
        CollectionAssert.AreEqual(expected, expected.Select(item => (item.Id, host.Store.Find(item.Id)!.State)).ToArray());

    /// <summary>The series seeds in the order in which their episodes started, without repetitions in a row.</summary>
    private static long[] StartedSeries(SeriesTestHost host)
    {
        var seeds = host.Brain.Started.Select(key => key.SeriesSeed).ToArray();
        return [.. seeds.Where((seed, index) => index == 0 || seeds[index - 1] != seed)];
    }
}
