using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Which episodes of whole series are recorded: every limit of the filter, the first ones, many at one moment.</summary>
[TestClass]
public sealed class SeriesRecordingChoiceTests
{
    private const long Seed = 42;
    private const EpisodeOutcome Won = EpisodeOutcome.ExitReached;
    private const EpisodeOutcome Lost = EpisodeOutcome.TurnLimitReached;

    public static IEnumerable<TestDataRow<(RecordingSettings Settings, int[] Expected)>> Filters
    {
        get
        {
            // Shortest path 2. Episodes 1 to 5 are won with 2, 3, 4, 5 and 6 steps, so 1, 1.5, 2, 2.5 and 3 times the path;
            // 6 and 7 are lost with 6 steps.
            yield return Case("Steps 3 to 5", new() { StepsFrom = 3, StepsTo = 5 }, 2, 3, 4);
            yield return Case("Steps from 6", new() { StepsFrom = 6 }, 5, 6, 7);
            yield return Case("Steps from 7", new() { StepsFrom = 7 });
            yield return Case("Steps to 6", new() { StepsTo = 6 }, 1, 2, 3, 4, 5, 6, 7);
            yield return Case("Steps to 5", new() { StepsTo = 5 }, 1, 2, 3, 4);
            yield return Case("Path 1.5 to 2.5", new() { PathFrom = 1.5m, PathTo = 2.5m }, 2, 3, 4);
            yield return Case("Path to 1.5", new() { PathTo = 1.5m }, 1, 2);
            yield return Case("Path to 1.49", new() { PathTo = 1.49m }, 1);
            yield return Case("Path from 1.51", new() { PathFrom = 1.51m }, 3, 4, 5);
            yield return Case("Path from 1", new() { PathFrom = 1 }, 1, 2, 3, 4, 5);
            yield return Case("Won", new() { Outcome = Won }, 1, 2, 3, 4, 5);
            yield return Case("Lost from 6", new() { Outcome = Lost, StepsFrom = 6 }, 6, 7);
            yield return Case("Lost to 5", new() { Outcome = Lost, StepsTo = 5 });
            yield return Case("Won from 6", new() { Outcome = Won, StepsFrom = 6 }, 5);
            yield return Case(
                "Every condition", new() { Outcome = Won, StepsFrom = 3, StepsTo = 5, PathFrom = 2, PathTo = 3 }, 3, 4);

            static TestDataRow<(RecordingSettings, int[])> Case(
                string name, RecordingSettings settings, params int[] expected) =>
                new((settings, expected)) { DisplayName = name };
        }
    }

    [TestMethod]
    [DynamicData(nameof(Filters))]
    public async Task ExactlyTheMatchingEpisodesAreRecorded(RecordingSettings settings, int[] expected)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Plays = (key, step) =>
            key.Number <= 5 && step >= key.Number ? ActorAction.Right : ActorAction.Stay;

        // One thread, so the order in which the episodes end is known.
        var all = await host.StartAsync(Command(settings));
        var limited = await host.StartAsync(Command(settings with { Maximum = 1 }));
        await host.Store.UntilStateAsync(limited, SeriesState.Completed);

        Assert.AreSequenceEqual(
            [(Won, 2), (Won, 3), (Won, 4), (Won, 5), (Won, 6), (Lost, 6), (Lost, 6)],
            host.Store.GetResults(all).Select(result => (result.Outcome, result.Steps)));
        Assert.IsTrue(host.Store.GetResults(all).All(result => result.ShortestPath == 2));
        Assert.AreSequenceEqual(expected, GetRecorded(host, all));
        Assert.AreSequenceEqual(expected.Take(1), GetRecorded(host, limited));
        Assert.AreEqual(expected.Length, (await host.ListRecordingsAsync(all, 0, 10)).Matching);
        Assert.AreEqual(expected.Length, (await host.ListRecordingsAsync(limited, 0, 10)).Matching);

        static StartSeriesCommand Command(RecordingSettings recording) => new(
            new SeriesSettings { Episodes = 7, Map = null, MaxTurns = 6, ActorSpeed = 1 },
            Seed,
            Threads: 1,
            recording,
            Map: TextWorld.Parse("A.E"));
    }

    /// <summary>The shortest path is the diagonal one of 2 steps, so 3 steps are 1.5 times the path.</summary>
    [TestMethod]
    [DataRow("1.5", 1)]
    [DataRow("1.49", 0)]
    public async Task PathOfTheFilterIsTheOneWithDiagonals(string pathTo, int expected)
    {
        ActorAction[] actions = [ActorAction.Right, ActorAction.Up, ActorAction.UpRight];
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Plays = (_, step) => actions[step - 1];

        var id = await host.StartAsync(new StartSeriesCommand(
            new SeriesSettings { Episodes = 1, Map = null, MaxTurns = 6, ActorSpeed = 1 },
            Seed,
            Threads: 1,
            new RecordingSettings { PathTo = decimal.Parse(pathTo, System.Globalization.CultureInfo.InvariantCulture) },
            Map: TextWorld.Parse("..E/.../A..")));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        var result = host.Store.GetResults(id).Single();
        Assert.AreEqual((Won, 3, 2), (result.Outcome, result.Steps, result.ShortestPath));
        Assert.HasCount(expected, GetRecorded(host, id));
        Assert.AreEqual(expected, (await host.ListRecordingsAsync(id, 0, 10)).Matching);
    }

    [TestMethod]
    public async Task FirstHundredAreRecordedByDefaultAndNoMessageTellsIt()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();

        var with = await host.StartAsync(episodes: 150, Seed, threads: 1, new RecordingSettings());
        await host.Store.UntilStateAsync(with, SeriesState.Completed);
        await host.Log.UntilAsync(LogLevel.Information, $"Series {with} completed");
        var recordingMessages = GetMessages();
        var without = await host.StartAsync(episodes: 150, Seed, threads: 1);
        await host.Log.UntilAsync(LogLevel.Information, $"Series {without} completed");

        Assert.AreSequenceEqual(Enumerable.Range(1, 100), GetRecorded(host, with));
        Assert.IsEmpty(GetRecorded(host, without));
        Assert.HasCount(3, recordingMessages, string.Join('\n', recordingMessages));
        Assert.HasCount(6, GetMessages());

        string[] GetMessages() =>
            [.. host.Log.Entries.Where(entry => entry.Level > LogLevel.Debug).Select(entry => entry.Message)];
    }

    /// <summary>The episodes end in waves of eight, and the last place is taken in the middle of a wave.</summary>
    [TestMethod]
    public async Task MaximumHoldsWhenManyEpisodesEndAtTheSameMoment()
    {
        const int threads = 8;
        const int episodes = 25 * threads;
        for (var round = 0; round < 20; round++)
        {
            await using var host = new SeriesTestHost();
            await host.StartReadyWorkerAsync();
            using var wave = new Barrier(threads);
            host.Brain.OnPlay = _ => Assert.IsTrue(wave.SignalAndWait(StateWatch.HangLimit));
            var maximum = (5 * threads) + 1 + (round % threads);

            var id = await host.StartAsync(episodes, Seed, threads, new RecordingSettings { Maximum = maximum });
            await host.Store.UntilStateAsync(id, SeriesState.Completed);

            Assert.HasCount(maximum, GetRecorded(host, id));
            host.AssertResults(id, Enumerable.Range(1, episodes));
        }
    }

    /// <summary>Everything in memory is gone, and nobody tells the database.</summary>
    [TestMethod]
    public async Task MaximumIsReachedAndNotExceededAfterACrash()
    {
        await using var crashed = new SeriesTestHost(bufferBytes: 1);
        await crashed.StartReadyWorkerAsync();
        var lost = crashed.Store.HoldSave(
            save => save.Results > 0 && crashed.Store.Saves.Any(before => before.Results > 0));
        var id = await crashed.StartAsync(episodes: 10, Seed, threads: 1, new RecordingSettings { Maximum = 3 });
        await lost.Reached;

        await using var host = new SeriesTestHost(before: crashed);
        host.Brain.Know(Seed, 10);
        host.StartWorker();
        await host.Store.UntilStateAsync(id, SeriesState.Interrupted);
        Assert.AreSequenceEqual([1], GetRecorded(host, id));
        host.AssertResults(id, [1]);

        await host.Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        Assert.HasCount(3, GetRecorded(host, id));
        Assert.AreEqual(1, GetRecorded(host, id)[0]);
        host.AssertResults(id, Enumerable.Range(1, 10));

        // Only so that the first host can be disposed.
        await crashed.RequestShutdownAsync();
        lost.Fail(new DatabaseLostException("planned"));
    }

    private static int[] GetRecorded(SeriesTestHost host, long id) =>
        [.. host.Store.GetRecordings(id).Select(recording => recording.Number)];
}
