using System.Text;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0023, part D: who asks for the probabilities of the moves, and what is kept of them.</summary>
[TestClass]
public sealed class RecordedProbabilitiesTests
{
    private const long Seed = 42;

    /// <summary>The asked ones of the brain: different in every step.</summary>
    private static MoveProbabilities Get(EpisodeKey key, int step) =>
        new((byte)key.Number, (byte)step, 3, 4, 5, 6, 7, 8, 9);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SeriesAsksOnlyWithTheSettingAndWhileItCanRecord(bool withProbabilities)
    {
        var setups = new List<EpisodeSetup>();
        await using var host = new SeriesTestHost(wrapRunner: real => new Listener(real, setups));
        await host.StartReadyWorkerAsync();
        host.Brain.Probabilities = Get;
        var recording = new RecordingSettings { Maximum = 2, WithProbabilities = withProbabilities };

        var id = await host.StartAsync(episodes: 4, Seed, threads: 1, recording);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        Assert.AreSequenceEqual(
            [withProbabilities, withProbabilities, false, false], setups.Select(setup => setup.WithProbabilities));
        Assert.AreEqual(recording, (await host.GetAsync(id)).Recording);
        var saved = host.Store.GetRecordings(id);
        Assert.HasCount(2, saved);
        for (var number = 1; number <= 2; number++)
        {
            var json = Encoding.UTF8.GetString(saved[number - 1].Body);
            Assert.AreEqual(
                withProbabilities, json.Contains($"\"probabilities\":[{number},1,3,4,5,6,7,8,9]", StringComparison.Ordinal), json);
            Assert.AreEqual(withProbabilities, json.Contains("probabilities", StringComparison.Ordinal), json);
            MoveProbabilities? expected = withProbabilities ? Get(new EpisodeKey(Seed, number), 1) : null;
            Assert.AreEqual(expected, Assert.ContainsSingle((await host.GetRecordingAsync(id, number)).Steps).Probabilities);
            Assert.AreEqual(expected, Assert.ContainsSingle((await host.GetRecordingStepsAsync(id, number)).Items).Probabilities);
        }
    }

    [TestMethod]
    public async Task SeriesWithoutRecordingNeverAsks()
    {
        var setups = new List<EpisodeSetup>();
        await using var host = new SeriesTestHost(wrapRunner: real => new Listener(real, setups));
        await host.StartReadyWorkerAsync();

        var id = await host.StartAsync(episodes: 3, Seed);
        await host.Store.UntilStateAsync(id, SeriesState.Completed);

        Assert.HasCount(3, setups);
        Assert.IsFalse(setups.Any(setup => setup.WithProbabilities));
    }

    [TestMethod]
    public async Task LiveRunHasThemAndItsSavedSeriesTheSame()
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Probabilities = Get;
        host.Brain.Plays = (_, step) => step == 4 ? ActorAction.Stay : step % 2 == 1 ? ActorAction.Left : ActorAction.Up;
        var run = host.StartLiveRun(new LiveRunSettings { Map = SeriesBrain.Map, MaxTurns = 3, ActorSpeed = 2 }, Seed);
        await host.UntilLiveRunEndedAsync(run);

        var played = host.GetLiveRunSteps(run).Items;
        Assert.AreSequenceEqual(
            Enumerable.Range(1, played.Count).Select(step => (MoveProbabilities?)Get(new EpisodeKey(Seed, 1), step)),
            played.Select(step => step.Probabilities));
        Assert.IsGreaterThan(1, played.Count);

        var saved = await host.SaveLiveRunAsync(run);
        await host.Store.UntilStateAsync(saved.Id, SeriesState.Completed);
        Assert.AreEqual(new RecordingSettings { Maximum = 1, WithProbabilities = true }, (await host.GetAsync(saved.Id)).Recording);
        Assert.AreSequenceEqual(
            played.Select(step => (step.Number, step.Action, step.Probabilities)),
            (await host.GetRecordingStepsAsync(saved.Id, 1)).Items.Select(step => (step.Number, step.Action, step.Probabilities)));
    }

    /// <summary>AC-29: one recording is above the limit only with them. The clock never moves, so only the bytes start a save.</summary>
    [TestMethod]
    [DataRow(true, 1)]
    [DataRow(false, 2)]
    public async Task TheirBytesCountForTheWaitingRecordings(bool withProbabilities, int inTheFirstSave)
    {
        var without = RecordingFormat.WriteRecording(
            TextWorld.Parse("AE"),
            [new(1, 1, new ActorId(1), ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(1, 0))])]).Length;
        await using var host = new SeriesTestHost(bufferBytes: without + 1);
        await host.StartReadyWorkerAsync();
        host.Brain.Probabilities = Get;
        host.Brain.Holds = key => key.Number > 2;

        var id = await host.StartAsync(
            episodes: 3, Seed, threads: 1, new RecordingSettings { WithProbabilities = withProbabilities });
        await host.Brain.UntilStartedAsync(3);
        await host.Watch.UntilAsync(() => host.Store.GetResults(id).Count == 2, "two results are saved");

        Assert.AreEqual(inTheFirstSave, host.Store.Saves.First(save => save.Results > 0).Results);
        host.Brain.Finish(new EpisodeKey(Seed, 3));
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
    }

    /// <summary>
    /// AC-29: the save of the first results is held back. The one episode that ends then fills the next batch only with them, and
    /// then no other one starts.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task EpisodesWaitDuringAHeldSaveOnlyWithThem(bool withProbabilities)
    {
        EpisodeStep step = new(1, 1, new ActorId(1), ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(1, 0))]);
        var without = RecordingFormat.WriteRecording(TextWorld.Parse("AE"), [step]).Length;
        var with = RecordingFormat.WriteRecording(
            TextWorld.Parse("AE"), [step with { Probabilities = Get(new EpisodeKey(Seed, 1), 1) }]).Length;
        Assert.IsGreaterThan(without + 1, with);
        await using var host = new SeriesTestHost(bufferBytes: without + 1);
        await host.StartReadyWorkerAsync();
        host.Brain.Probabilities = Get;
        host.Brain.Holds = _ => true;
        var heldSave = host.Store.HoldSave(save => save.Results > 0);

        var id = await host.StartAsync(
            episodes: 6, Seed, threads: 1, new RecordingSettings { WithProbabilities = withProbabilities });
        var inTheSave = withProbabilities ? 1 : 2;
        for (var number = 1; number <= inTheSave; number++)
        {
            await host.Brain.UntilStartedAsync(number);
            Assert.IsFalse(heldSave.Reached.IsCompleted);
            host.Brain.Finish(new EpisodeKey(Seed, number));
        }

        await heldSave.Reached;
        await host.Brain.UntilStartedAsync(inTheSave + 1);
        host.Brain.Finish(new EpisodeKey(Seed, inTheSave + 1));
        if (withProbabilities)
        {
            // The thread gets many chances to start one more.
            for (var chance = 0; chance < 20_000; chance++)
            {
                await Task.Yield();
            }

            Assert.HasCount(inTheSave + 1, host.Brain.Started);
        }
        else
        {
            await host.Brain.UntilStartedAsync(inTheSave + 2);
        }

        host.Brain.Holds = _ => false;
        if (!withProbabilities)
        {
            host.Brain.Finish(new EpisodeKey(Seed, inTheSave + 2));
        }

        heldSave.Release();
        await host.Store.UntilStateAsync(id, SeriesState.Completed);
        Assert.HasCount(6, host.Store.GetRecordings(id));
    }

    private sealed class Listener(IEpisodeRunner real, List<EpisodeSetup> setups) : IEpisodeRunner
    {
        public Task<EpisodeResult> RunAsync(
            EpisodeSetup setup, IEpisodeListener listener, CancellationToken cancellationToken)
        {
            lock (setups)
            {
                setups.Add(setup);
            }

            return real.RunAsync(setup, listener, cancellationToken);
        }
    }
}
