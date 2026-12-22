using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>How many episodes run at the same time, and where the number comes from.</summary>
[TestClass]
public sealed class SeriesThreadsTests
{
    private const long SeedA = 100;
    private const long SeedB = 200;

    [TestMethod]
    public async Task ExactlyAsManyEpisodesAsThreadsAreInProgress()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 100, SeedA, threads: 4);
        await host.Brain.UntilStartedAsync(4);

        // One ends, one starts.
        host.Brain.Finish(host.Brain.Started[0]);
        await host.Brain.UntilStartedAsync(5);

        // After the stop no loop runs any more, so one episode too many would be seen now.
        await host.StopAsync(id);
        Assert.HasCount(5, host.Brain.Started);
        Assert.HasCount(1, host.Store.GetResults(id));
    }

    [TestMethod]
    public async Task ChangedSettingsApplyToTheWaitingSeriesOnly()
    {
        await using var host = new SeriesTestHost();
        host.Settings["Series:Threads"] = "2";
        host.Settings["Series:FailedEpisodesLimit"] = "2";
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var running = await host.StartAsync(episodes: 10, SeedA);
        await host.Brain.UntilStartedAsync(2);
        var waiting = await host.StartAsync(episodes: 10, SeedB);
        Assert.IsNull((await host.GetAsync(waiting)).Threads);

        host.Settings["Series:Threads"] = "5";
        host.Settings["Series:FailedEpisodesLimit"] = "4";
        FailAll(SeedA);
        await host.Brain.UntilStartedAsync(2 + 5);

        // The limit of the running one is still 2.
        Assert.AreEqual((SeriesState.Failed, 2, 2), Get(running));
        Assert.AreEqual((SeriesState.Running, 0, 5), Get(waiting));
        Assert.AreEqual(5, (await host.GetAsync(waiting)).Threads);
        FailAll(SeedB);
        await host.Store.UntilStateAsync(waiting, SeriesState.Failed);
        Assert.AreEqual((SeriesState.Failed, 4, 5), Get(waiting));

        void FailAll(long seed)
        {
            foreach (var key in host.Brain.Started.Where(key => key.SeriesSeed == seed).ToArray())
            {
                host.Brain.Fail(key, new InvalidOperationException("planned failure"));
            }
        }

        (SeriesState, int, int?) Get(long id)
        {
            var series = host.Store.Find(id)!;
            return (series.State, series.Failed, series.UsedThreads);
        }
    }

    [TestMethod]
    public async Task ResumeKeepsOrReplacesTheRequestedNumber()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var id = await host.StartAsync(episodes: 20, SeedA, threads: 3);
        await AssertRunsWithAsync(3, started: 3);

        await host.ResumeAsync(id);
        await AssertRunsWithAsync(3, started: 6);

        await host.ResumeAsync(id, threads: 2);
        await AssertRunsWithAsync(2, started: 8);

        await host.ResumeAsync(id);
        await AssertRunsWithAsync(2, started: 10);

        async Task AssertRunsWithAsync(int threads, int started)
        {
            await host.Brain.UntilStartedAsync(started);
            Assert.AreEqual(threads, (await host.GetAsync(id)).Threads);
            await host.StopAsync(id);
            Assert.HasCount(started, host.Brain.Started);
        }
    }

    [TestMethod]
    public async Task KeptNumberIsLoweredOnASmallerComputer()
    {
        await using var before = new SeriesTestHost(processors: 12);
        await before.StartReadyWorkerAsync();
        before.Brain.Holds = _ => true;
        var id = await before.StartAsync(episodes: 20, SeedA, threads: 8);
        await before.Brain.UntilStartedAsync(8);
        await before.StopWorkerAsync();

        await using var host = new SeriesTestHost(processors: 4, before);
        host.Brain.Know(SeedA, 20);
        host.Brain.Holds = _ => true;
        await host.StartReadyWorkerAsync();
        await host.ResumeAsync(id);
        await host.Brain.UntilStartedAsync(4);

        Assert.AreEqual(4, (await host.GetAsync(id)).Threads);
        await host.StopAsync(id);
        Assert.HasCount(4, host.Brain.Started);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "should use 8 threads"));
    }
}
