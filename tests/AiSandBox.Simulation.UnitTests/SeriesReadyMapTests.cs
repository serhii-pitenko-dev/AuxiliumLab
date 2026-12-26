using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Series that start from a step of a recording or from a given map.</summary>
[TestClass]
public sealed class SeriesReadyMapTests
{
    private const long Seed = 42;
    private const long OtherSeed = 4242;

    /// <summary>The actor goes to the right: three steps, of which the last one reaches the exit.</summary>
    private static readonly WorldState Corridor = TextWorld.Parse("A..E/#...");

    [TestMethod]
    [DataRow(0, "A..E/#...")]
    [DataRow(1, ".A.E/#...")]
    [DataRow(2, "..AE/#...")]
    public async Task EveryEpisodeStartsFromTheStepOfTheRecording(int step, string map)
    {
        await using var host = await StartHostAsync();
        var source = await RecordCorridorAsync(host);
        var saves = host.Store.Saves.Count;
        var from = new RecordingStep(source, 1, step);

        var id = await host.StartAsync(Command(OtherSeed, episodes: 5) with { StartFrom = from });
        await host.CancelAsync(source);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        // One transaction each for the series with its map, the cancel, the start and the end.
        Assert.HasCount(saves + 4, host.Store.Saves);
        Assert.AreEqual(new ReadyMapSource { Width = 4, Height = 2, EnemyCount = 0, From = from }, (await host.GetAsync(id)).ReadyMap);
        var expected = TextWorld.Describe(TextWorld.Parse(map));
        Assert.AreEqual(expected, TextWorld.Describe((await host.GetResultsAsync(id)).ReadyMap!));
        for (var episode = 1; episode <= 5; episode++)
        {
            var recording = await host.GetRecordingAsync(id, episode);
            Assert.AreEqual(expected, TextWorld.Describe(recording.InitialState));
            Assert.AreEqual((1, 1), (recording.Steps[0].Number, recording.Steps[0].Turn));
            Assert.AreEqual((3 - step, 3 - step), (recording.Summary.Steps, recording.Summary.ShortestPath));
        }
    }

    /// <summary>Each problem hides the ones after it.</summary>
    [TestMethod]
    public async Task MissingSourceIsReportedBeforeAnInvalidState()
    {
        await using var host = await StartHostAsync();
        var source = await RecordCorridorAsync(host);
        var saves = host.Store.Saves.Count;

        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(() => StartFromAsync(99, 1, 0));
        await Assert.ThrowsExactlyAsync<RecordingNotFoundException>(() => StartFromAsync(source, 2, 99));
        await Assert.ThrowsExactlyAsync<RecordingStepNotFoundException>(() => StartFromAsync(source, 1, 4));
        foreach (var step in new[] { 3, -1 })
        {
            var invalid = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => StartFromAsync(source, 1, step));
            Assert.AreEqual(nameof(StartSeriesCommand.StartFrom), invalid.Setting);
        }

        host.Store.ReplaceRecording(source, 1, version: 99, "{}");
        await Assert.ThrowsExactlyAsync<RecordingUnreadableException>(() => StartFromAsync(source, 1, 0));
        await Assert.ThrowsExactlyAsync<RecordingUnreadableException>(() => host.GetRecordingAsync(source, 1));
        Assert.HasCount(1, (await host.ListRecordingsAsync(source, 0, 10)).Items);
        Assert.HasCount(saves, host.Store.Saves);

        Task<long> StartFromAsync(long series, int episode, int step) => host.StartAsync(
            Command(OtherSeed) with { StartFrom = new RecordingStep(series, episode, step) });
    }

    [TestMethod]
    public async Task ExactlyOneValidSourceIsAccepted()
    {
        await using var host = await StartHostAsync();
        var from = new RecordingStep(1, 1, 0);
        var none = Command(Seed);
        var generated = none with { Settings = none.Settings with { Map = SeriesBrain.Map } };
        StartSeriesCommand[] invalid =
        [
            none,
            generated with { Map = Corridor },
            generated with { StartFrom = from },
            none with { Map = Corridor, StartFrom = from },
            none with { Map = TextWorld.Parse("X.") },
            none with { Map = TextWorld.Parse("A#E") },
        ];

        foreach (var command in invalid)
        {
            var exception = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => host.StartAsync(command));
            Assert.AreEqual(nameof(StartSeriesCommand.Map), exception.Setting);
        }

        Assert.IsEmpty(host.Store.Saves);
    }

    [TestMethod]
    public async Task AcceptedMessageNamesTheSourceAndWhetherItRecords()
    {
        await using var host = await StartHostAsync();
        var fromJson = await RecordCorridorAsync(host);
        await host.StartAsync(Command(OtherSeed) with { StartFrom = new RecordingStep(fromJson, 1, 2), Recording = null });
        await host.StartAsync(episodes: 1, OtherSeed + 1);

        var messages = host.Log.Find(LogLevel.Information, "accepted").Select(entry => entry.Message).ToArray();

        Assert.HasCount(3, messages);
        Assert.Contains("map from JSON, recording RecordingSettings", messages[0]);
        Assert.Contains($"map from step 2 of episode 1 of series {fromJson}, recording off", messages[1]);
        Assert.Contains("map generated, recording off", messages[2]);
    }

    /// <summary>The clock does not move, so the worker does not wait before it chooses again.</summary>
    [TestMethod]
    public async Task UnreadableReadyMapEndsOnlyItsSeriesAndTheQueueGoesOn()
    {
        await using var host = await StartHostAsync();
        host.Brain.Holds = key => key.SeriesSeed == Seed;
        await host.StartAsync(Command(Seed) with { Map = Corridor });
        await host.Brain.UntilStartedAsync(1);
        var damaged = await host.StartAsync(Command(OtherSeed) with { Map = Corridor });
        var missing = await host.StartAsync(Command(OtherSeed + 1) with { Map = Corridor });
        var next = await host.StartAsync(Command(OtherSeed + 2) with { Map = Corridor });
        host.Store.ReplaceReadyMap(damaged, version: 1, """{"width":4}""");
        host.Store.ReplaceReadyMap(missing, version: 1, json: null);
        var stateWhenLogged = new List<SeriesState>();
        host.Log.OnEntry = entry =>
        {
            if (entry.Level == LogLevel.Error)
            {
                stateWhenLogged.Add(host.Store.Find(stateWhenLogged.Count == 0 ? damaged : missing)!.State);
            }
        };

        host.Brain.Finish(new EpisodeKey(Seed, 1));
        await host.Store.UntilStateAsync(next, SeriesState.Completed);

        foreach (var id in new[] { damaged, missing })
        {
            var series = await host.GetAsync(id);
            Assert.AreEqual(
                (SeriesState.Failed, SeriesFailureReason.ReadyMapUnreadable, 0),
                (series.State, series.FailureReason, series.Done));
            Assert.IsNotNull(series.Ended);
            Assert.IsNull((await host.GetResultsAsync(id)).ReadyMap);
            var error = Assert.ContainsSingle(host.Log.Find(LogLevel.Error, $"Series {id} "));
            Assert.AreEqual(ErrorCodes.RecordingUnreadable, ((AppException)error.Exception!).Code);
        }

        CollectionAssert.AreEqual(new[] { SeriesState.Failed, SeriesState.Failed }, stateWhenLogged);
        CollectionAssert.AreEqual(
            new[] { Seed, OtherSeed + 2 }, host.Brain.Started.Select(key => key.SeriesSeed).ToArray());
    }

    [TestMethod]
    public async Task StoppedSeriesGoesOnWithItsMapAfterARestart()
    {
        await using var before = await StartHostAsync();
        before.Brain.Holds = key => key.Number > 1;
        var id = await before.StartAsync(Command(Seed, episodes: 3) with { Map = Corridor, Threads = 1 });
        await before.Brain.UntilStartedAsync(2);
        await before.StopAsync(id);
        await before.StopWorkerAsync();

        await using var host = new SeriesTestHost(before: before);
        host.Brain.Acts = _ => ActorAction.Right;
        host.Brain.Know(Seed, 3);
        await host.StartReadyWorkerAsync();
        await host.ResumeAsync(id);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        for (var episode = 1; episode <= 3; episode++)
        {
            Assert.AreEqual(
                TextWorld.Describe(Corridor),
                TextWorld.Describe((await host.GetRecordingAsync(id, episode)).InitialState));
        }
    }

    private static async Task<SeriesTestHost> StartHostAsync()
    {
        var host = new SeriesTestHost();
        host.Brain.Acts = _ => ActorAction.Right;
        await host.StartReadyWorkerAsync();
        return host;
    }

    /// <summary>One recorded episode with three steps.</summary>
    private static async Task<long> RecordCorridorAsync(SeriesTestHost host)
    {
        var id = await host.StartAsync(Command(Seed) with { Map = Corridor });
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        return id;
    }

    /// <summary>Without a source of the maps. Records everything.</summary>
    private static StartSeriesCommand Command(long seed, int episodes = 1) => new(
        new SeriesSettings { Episodes = episodes, Map = null, MaxTurns = 3, ActorSpeed = 2 },
        seed,
        Threads: null,
        new RecordingSettings());
}
