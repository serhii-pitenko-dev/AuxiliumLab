using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The deletion of recordings and of their series at the same moment as the start of a series. Each test holds the save of
/// the first one back, so the other comes in the middle of it.
/// </summary>
[TestClass]
public sealed class SeriesDeletionOrderTests
{
    private const long Seed = 42;
    private const long OtherSeed = 4242;

    [TestMethod]
    public async Task SeriesDoesNotStartInTheMiddleOfADeletion()
    {
        await using var host = new SeriesTestHost();
        var id = await QueueBehindARunningSeriesAsync(host);
        var deletion = host.Store.HoldSave(save => save.RemovedRecordings > 0);

        var delete = host.DeleteRecordingsAsync(id);
        await deletion.Reached;
        await EndFirstSeriesAsync(host);
        await GiveChancesAsync();
        Assert.AreEqual(SeriesState.Queued, host.Store.Find(id)!.State);
        Assert.AreEqual(3, CountStarted(host));
        deletion.Release();
        await delete;

        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertRecorded(host, id, 3, 4);
        host.AssertResults(id, Enumerable.Range(1, 6));
        Assert.AreEqual(6, (await host.ListRecordingsAsync(id, 0, 1)).Matching);
    }

    [TestMethod]
    public async Task DeletionInTheMiddleOfAStartIsRefused()
    {
        await using var host = new SeriesTestHost();
        var id = await QueueBehindARunningSeriesAsync(host);
        var start = host.Store.HoldSave(save => save.Has(SeriesState.Running));

        host.Brain.Finish(new EpisodeKey(OtherSeed, 1));
        await start.Reached;
        var delete = host.DeleteRecordingsAsync(id);
        await GiveChancesAsync();
        Assert.IsFalse(delete.IsCompleted);
        start.Release();

        await Assert.ThrowsExactlyAsync<SeriesStateException>(() => delete);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        AssertRecorded(host, id, 1, 2);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Its recordings are deleted")]
    [DataRow(true, DisplayName = "The series is cancelled")]
    public async Task StartInTheMiddleOfTheDeletionOfItsSourceCreatesNothing(bool cancel)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var source = await RecordAsync(host);
        var deletion = host.Store.HoldSave(save => save.RemovedRecordings + save.Removed.Count > 0);

        var delete = cancel ? host.CancelAsync(source) : host.DeleteRecordingsAsync(source);
        await deletion.Reached;
        var start = host.StartAsync(FromRecording(source));
        await GiveChancesAsync();
        Assert.IsFalse(start.IsCompleted);
        deletion.Release();
        await delete;

        if (cancel)
        {
            await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => start);
        }
        else
        {
            await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(() => start);
        }

        Assert.IsNull(host.Store.Find(source + 1));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "Its recordings are deleted")]
    [DataRow(true, DisplayName = "The series is cancelled")]
    public async Task DeletionOfTheSourceInTheMiddleOfAStartComesAfterIt(bool cancel)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var source = await RecordAsync(host);
        var saved = host.Store.HoldSave(save => save.Has(SeriesState.Queued));

        var start = host.StartAsync(FromRecording(source));
        await saved.Reached;
        var delete = cancel ? host.CancelAsync(source) : host.DeleteRecordingsAsync(source);
        await GiveChancesAsync();
        Assert.IsFalse(delete.IsCompleted);
        saved.Release();
        var id = await start;
        await delete;

        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        Assert.IsEmpty(host.Store.GetRecordings(source));
        Assert.AreEqual(new RecordingStep(source, 1, 0), (await host.GetAsync(id)).ReadyMap!.From);
        Assert.HasCount(2, host.Store.GetResults(id));
    }

    /// <summary>
    /// A series of 6 with a maximum of 2 and the recordings 1 and 2, resumed and queued behind a running one.
    /// </summary>
    private static async Task<long> QueueBehindARunningSeriesAsync(SeriesTestHost host)
    {
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = key => key.SeriesSeed == OtherSeed || key.Number > 2;
        var id = await host.StartAsync(episodes: 6, Seed, threads: 1, new RecordingSettings { Maximum = 2 });
        await host.Brain.UntilStartedAsync(3);
        await host.StopAsync(id);
        AssertRecorded(host, id, 1, 2);
        await host.StartAsync(episodes: 1, OtherSeed);
        await host.Brain.UntilStartedAsync(4);
        host.Brain.Holds = _ => false;
        await host.ResumeAsync(id);
        return id;
    }

    private static async Task EndFirstSeriesAsync(SeriesTestHost host)
    {
        host.Brain.Finish(new EpisodeKey(OtherSeed, 1));
        await host.Watch.UntilAsync(
            () => host.Store.Saves.Any(save => save.Results == 1 && save.Has(SeriesState.Completed)), "the first has ended");
    }

    private static async Task<long> RecordAsync(SeriesTestHost host)
    {
        var id = await host.StartAsync(episodes: 1, Seed, recording: new RecordingSettings());
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        return id;
    }

    private static StartSeriesCommand FromRecording(long source) => new(
        new SeriesSettings { Episodes = 2, Map = null, MaxTurns = 1, ActorSpeed = 1 },
        OtherSeed,
        Threads: null,
        StartFrom: new RecordingStep(source, 1, 0));

    private static int CountStarted(SeriesTestHost host) => host.Brain.Started.Count(key => key.SeriesSeed == Seed);

    private static async Task GiveChancesAsync()
    {
        for (var chance = 0; chance < 20_000; chance++)
        {
            await Task.Yield();
        }
    }

    private static void AssertRecorded(SeriesTestHost host, long id, params int[] numbers) => Assert.AreSequenceEqual(
        numbers, host.Store.GetRecordings(id).Select(recording => recording.Number));
}
