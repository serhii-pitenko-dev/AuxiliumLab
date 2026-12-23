using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>A start that is repeated with the same request key.</summary>
[TestClass]
public sealed class SeriesRequestKeyTests
{
    private const long Seed = 42;
    private const long OtherSeed = 4242;
    private const string Key = "key-1";

    [TestMethod]
    public async Task RepeatedStartGivesTheSameSeriesAsLongAsItExists()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var first = await host.StartForAnswerAsync(Command(Seed, Key));
        Assert.AreEqual(new StartedSeries(first.Id, Seed, Created: true), first);
        await host.Store.UntilStateAsync(first.Id, SeriesState.Completed);

        // The rest of the command is not compared.
        Assert.AreEqual(first with { Created = false }, await host.StartForAnswerAsync(Command(OtherSeed, Key)));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, "accepted"));

        foreach (var key in new[] { "KEY-1", "key-2", null, null })
        {
            Assert.IsTrue((await host.StartForAnswerAsync(Command(Seed, key))).Created);
        }

        await host.CancelAsync(first.Id);
        var again = await host.StartForAnswerAsync(Command(Seed, Key));
        Assert.IsTrue(again.Created);
        Assert.AreNotEqual(first.Id, again.Id);
    }

    [TestMethod]
    public async Task StartsAtTheSameTimeCreateOneSeries()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var answers = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Task.Run(() => host.StartForAnswerAsync(Command(Seed, Key)))));

        Assert.ContainsSingle(answers.Where(answer => answer.Created));
        Assert.ContainsSingle(answers.Select(answer => answer.Id).Distinct());
    }

    /// <summary>The recording is gone, but the series that was started from it is there.</summary>
    [TestMethod]
    public async Task RepeatedStartDoesNotNeedItsSource()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var source = await host.StartAsync(episodes: 1, OtherSeed, recording: new RecordingSettings());
        await host.Store.UntilStateAsync(source, SeriesState.Completed);
        var command = Command(Seed, Key) with
        {
            Settings = new SeriesSettings { Episodes = 1, Map = null, MaxTurns = 1, ActorSpeed = 1 },
            StartFrom = new RecordingStep(source, 1, 0),
        };
        var first = await host.StartForAnswerAsync(command);
        await host.CancelAsync(source);

        Assert.AreEqual(first with { Created = false }, await host.StartForAnswerAsync(command));
    }

    /// <summary>
    /// The save of the first start is given up and committed only after the second one has looked for its key. The database
    /// then refuses the second save, which is no loss: the series that runs in the meantime goes on.
    /// </summary>
    [TestMethod]
    public async Task SaveThatIsCommittedLateIsFoundAndInterruptsNothing()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        var late = host.Store.HoldSave(HasKey);
        var first = host.StartForAnswerAsync(Command(Seed, Key));
        await late.Reached;
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => first);
        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);

        host.Brain.Holds = key => key.SeriesSeed == OtherSeed;
        var running = await host.StartAsync(episodes: 1, OtherSeed);
        await host.Brain.UntilStartedAsync(1);
        var refused = host.Store.HoldSave(HasKey);
        var second = host.StartForAnswerAsync(Command(Seed, Key));
        await refused.Reached;
        late.Release();
        await host.Watch.UntilAsync(() => host.Store.Saves.Any(HasKey), "the first start is committed");
        refused.Release();

        var answer = await second;
        Assert.IsFalse(answer.Created);
        Assert.AreEqual(Key, host.Store.Find(answer.Id)!.RequestKey);
        Assert.HasCount(1, host.Store.Saves.Where(HasKey));
        Assert.AreEqual(SeriesState.Running, host.Store.Find(running)!.State);
        Assert.HasCount(1, host.Log.Find(LogLevel.Warning, "The database is lost"));

        host.Brain.Finish(new EpisodeKey(OtherSeed, 1));
        await host.Store.UntilStateAsync(running, SeriesState.Completed);
        await host.Store.UntilStateAsync(answer.Id, SeriesState.Completed);

        static bool HasKey(SeriesSave save) =>
            save.Series.Any(series => series.RequestKey == Key && series.State == SeriesState.Queued);
    }

    private static StartSeriesCommand Command(long seed, string? key) => new(
        new SeriesSettings { Episodes = 1, Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 },
        seed,
        Threads: null,
        RequestKey: key);
}
