using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The filters of the list of series. That the database understands them is tested with the real one.</summary>
[TestClass]
public sealed class SeriesListTests
{
    [TestMethod]
    public async Task FiltersAloneAndTogetherHaveTheirItemsAndTotal()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var plain = await host.StartAsync(episodes: 1, seed: 1);

        // Its key only looks similar.
        var withKey = (await host.StartForAnswerAsync(new StartSeriesCommand(
            new SeriesSettings { Episodes = 1, Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 },
            Seed: 2,
            Threads: null,
            RequestKey: "live-1"))).Id;
        var saved = await SaveLiveRunAsync(host, seed: 3);
        foreach (var id in new[] { plain, withKey, saved })
        {
            await host.Store.UntilStateAsync(id, SeriesState.Completed);
        }

        host.Brain.Holds = key => key.SeriesSeed == 4;
        var running = await host.StartAsync(episodes: 1, seed: 4);
        await host.Store.UntilStateAsync(running, SeriesState.Running);
        var queued = await host.StartAsync(episodes: 1, seed: 5);
        var savedQueued = await SaveLiveRunAsync(host, seed: 6);
        SeriesState[] unfinished = [SeriesState.Running, SeriesState.Queued, SeriesState.Interrupted];

        await AssertListAsync(new SeriesFilter(), savedQueued, queued, running, saved, withKey, plain);
        await AssertListAsync(new SeriesFilter { Origin = SeriesOrigin.LiveRun }, savedQueued, saved);
        await AssertListAsync(new SeriesFilter { Origin = SeriesOrigin.Series }, queued, running, withKey, plain);
        await AssertListAsync(new SeriesFilter { States = unfinished }, savedQueued, queued, running);
        await AssertListAsync(new SeriesFilter { States = [SeriesState.Completed] }, saved, withKey, plain);
        await AssertListAsync(new SeriesFilter { Origin = SeriesOrigin.LiveRun, States = unfinished }, savedQueued);
        await AssertListAsync(new SeriesFilter { Origin = SeriesOrigin.Series, States = unfinished }, queued, running);
        await AssertListAsync(new SeriesFilter { States = [SeriesState.Failed] });

        // Every page has the total of the whole list.
        async Task AssertListAsync(SeriesFilter filter, params long[] expected)
        {
            for (var skip = 0; skip <= expected.Length; skip++)
            {
                var page = await host.ListAsync(filter, skip, take: 2);
                Assert.AreSequenceEqual(expected.Skip(skip).Take(2), page.Items.Select(series => series.Id));
                Assert.AreEqual(expected.Length, page.Total);
            }
        }
    }

    private static async Task<long> SaveLiveRunAsync(SeriesTestHost host, long seed)
    {
        var id = host.StartLiveRun(
            new LiveRunSettings { Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 }, seed);
        await host.UntilLiveRunEndedAsync(id);
        return (await host.SaveLiveRunAsync(id)).Id;
    }
}
