using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Series, live runs and presets with a trained model. The episodes are played by the brain of the tests, which does not ask the
/// model; <see cref="TestModelLoader.Loaded"/> has the models that are not disposed yet.
/// </summary>
[TestClass]
public sealed class ModelInPlayTests
{
    /// <summary>What <see cref="TrainingRunTests.Create"/> trains with.</summary>
    private const int Radius = 10;

    private const long Seed = 100;

    [TestMethod]
    public async Task EpisodesOfASeriesShareOneModelUntilTheLastOneHasEnded()
    {
        var setups = new List<EpisodeSetup>();
        await using var host = new SeriesTestHost(wrapRunner: real => new Listener(real, setups));
        await host.StartReadyWorkerAsync();
        var id = await TrainAsync(host);
        host.Brain.Holds = key => key.Number > 4;

        var series = await host.StartAsync(CreateSeries(id, episodes: 6, threads: 2));
        await host.Brain.UntilStartedAsync(6);
        Assert.AreEqual(1, host.Models.Loaded);
        host.Brain.Finish(new EpisodeKey(Seed, 5));
        Assert.AreEqual(1, host.Models.Loaded);
        host.Brain.Finish(new EpisodeKey(Seed, 6));

        await host.Store.UntilStateAsync(series, SeriesState.Completed);
        await host.Models.UntilDisposedAsync();
        Assert.HasCount(6, setups);
        Assert.HasCount(1, setups.Select(setup => setup.Model).Distinct());
        Assert.AreEqual((Radius, Radius), (setups[0].VisionRadius, setups[0].Model!.VisionRadius));
        host.AssertResults(series, Enumerable.Range(1, 6));
        Assert.AreEqual(new UsedModel("Mine", false), (await host.GetAsync(series)).Model);
    }

    /// <summary>Not before the episode that is still played has ended.</summary>
    [TestMethod]
    [DataRow("stop")]
    [DataRow("cancel")]
    [DataRow("shutdown")]
    [DataRow("loss")]
    public async Task ModelIsDisposedAfterEveryEarlyEnd(string end)
    {
        HeldEpisodeRunner held = null!;
        await using var host = new SeriesTestHost(wrapRunner: real => held = new HeldEpisodeRunner(real, atMap: true));
        await host.StartReadyWorkerAsync();
        var series = await host.StartAsync(CreateSeries(await TrainAsync(host), episodes: 3));
        await held.Reached;
        if (end == "loss")
        {
            host.Store.Available = false;
        }

        var command = end switch
        {
            "stop" => host.StopAsync(series),
            "cancel" => host.CancelAsync(series),
            "shutdown" => host.StopWorkerAsync(),
            _ => Task.CompletedTask,
        };
        Assert.AreEqual(1, host.Models.Loaded);
        Assert.IsFalse(end != "loss" && command.IsCompleted);
        held.Release();
        await command;

        await host.Models.UntilDisposedAsync();
        host.Store.Available = true;
    }

    [TestMethod]
    public async Task ModelIsDisposedAfterTooManyFailedEpisodes()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        host.Brain.OnPlay = _ => throw new InvalidOperationException("planned");

        var series = await host.StartAsync(CreateSeries(id, episodes: 2));

        await host.Store.UntilStateAsync(series, SeriesState.Failed);
        await host.Models.UntilDisposedAsync();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ModelThatCannotBeLoadedFailsTheSeriesAndTheQueueGoesOn(bool isMissing)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        host.Store.SetModelFile(id, isMissing ? null : TestTrainer.BadModel);

        var series = await host.StartAsync(CreateSeries(id));
        var next = await host.StartAsync(episodes: 1, seed: 200);

        await host.Store.UntilStateAsync(next, SeriesState.Completed);
        var failed = await host.GetAsync(series);
        Assert.AreEqual(
            (SeriesState.Failed, SeriesFailureReason.ModelUnreadable, 0), (failed.State, failed.FailureReason, failed.Done));
        Assert.HasCount(1, host.Log.Entries.Where(entry => entry.Exception is ModelUnreadableException));
        Assert.AreEqual(0, host.Models.Loaded);
    }

    /// <summary>The results from before stay, and with the series the model is still in use as long as it can be resumed.</summary>
    [TestMethod]
    public async Task ResumedSeriesAfterARestartPlaysWithItsModel()
    {
        await using var before = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(before);
        var series = await StartHeldSeriesAsync(before, id);
        var shutdown = before.StopWorkerAsync();
        before.Brain.Finish(new EpisodeKey(Seed, 2));
        await shutdown;

        var setups = new List<EpisodeSetup>();
        await using var host = new SeriesTestHost(before: before, wrapRunner: real => new Listener(real, setups));
        await host.StartReadyWorkerAsync();
        Assert.AreSequenceEqual(
            [series], (await Assert.ThrowsExactlyAsync<ModelInUseException>(() => host.CancelTrainingAsync(id))).SeriesIds);
        host.Brain.Know(Seed, 3);
        await host.ResumeAsync(series);

        await host.Store.UntilStateAsync(series, SeriesState.Completed);
        Assert.IsTrue(setups.TrueForAll(setup => setup.Model is { VisionRadius: Radius }));
        host.AssertResults(series, Enumerable.Range(1, 3));
        await host.Models.UntilDisposedAsync();
    }

    [TestMethod]
    public async Task ResumeWithADamagedModelFailsAndKeepsTheResults()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        var series = await StartHeldSeriesAsync(host, id);
        var stop = host.StopAsync(series);
        host.Brain.Finish(new EpisodeKey(Seed, 2));
        await stop;
        Assert.AreEqual(1, (await host.GetAsync(series)).Done);
        host.Store.SetModelFile(id, TestTrainer.BadModel);

        await host.ResumeAsync(series);

        await host.Store.UntilStateAsync(series, SeriesState.Failed);
        var failed = await host.GetAsync(series);
        Assert.AreEqual((SeriesFailureReason.ModelUnreadable, 1), (failed.FailureReason, failed.Done));
    }

    [TestMethod]
    public async Task RadiusComesFromTheModelAndAnotherOneIsRefused()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        var command = CreateSeries(id);
        var other = command with { Settings = command.Settings with { VisionRadius = 5 } };
        var liveRun = CreateLiveRun(id) with { VisionRadius = 5 };
        var preset = new PresetSettings { ActorBrain = BrainKind.TrainedModel, ModelId = id, EnemyAmount = EnemyAmount.Fixed(0) };

        await AssertRefusedAsync("VisionRadius", () => host.StartAsync(other));
        await AssertRefusedAsync("VisionRadius", () => host.StartLiveRunAsync(liveRun, Seed));
        await AssertRefusedAsync("VisionRadius", () => host.SavePresetAsync("a", preset));

        var series = await host.StartAsync(other with { UseRadiusOfModel = true });
        Assert.AreEqual(Radius, (await host.GetAsync(series)).Settings.VisionRadius);
        var run = await host.StartLiveRunAsync(liveRun, Seed + 1, useRadiusOfModel: true);
        Assert.AreEqual(Radius, host.GetLiveRun(run).Settings.VisionRadius);
        var added = await host.SavePresetForAnswerAsync("a", preset, useRadiusOfModel: true);
        Assert.AreEqual((Radius, "Mine"), (added.Settings.VisionRadius, added.ModelName));
        Assert.AreEqual(
            new Preset(added.Id, "a", preset with { VisionRadius = Radius }, "Mine"),
            (await host.ListPresetsAsync()).Single(item => item.Name == "a"));
    }

    /// <summary>One that does not exist, one that is still trained, and a model or its brain alone.</summary>
    [TestMethod]
    public async Task ModelThatCannotBeChosenIsRefused()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Hold(message => message.Number == 10);
        var running = await host.StartTrainingAsync(TrainingRunTests.Create(maxTurns: 100, stages: 1));

        foreach (var (brain, model) in new (BrainKind, long?)[]
        {
            (BrainKind.TrainedModel, 99),
            (BrainKind.TrainedModel, running),
            (BrainKind.TrainedModel, null),
            (BrainKind.Random, running),
        })
        {
            var series = CreateSeries(1);
            await AssertRefusedAsync("ModelId", () => host.StartAsync(
                series with { Settings = series.Settings with { ActorBrain = brain, ModelId = model } }));
            await AssertRefusedAsync("ModelId", () => host.StartLiveRunAsync(
                CreateLiveRun(1) with { ActorBrain = brain, ModelId = model }, Seed));
            await AssertRefusedAsync("ModelId", () => host.SavePresetAsync(
                "a", new PresetSettings { ActorBrain = brain, ModelId = model, VisionRadius = Radius }));
        }

        Assert.HasCount(1, await host.ListPresetsAsync());
        Assert.IsNull(host.GetCurrentLiveRun());
    }

    /// <summary>The model of the last finished stage of a failed training can play.</summary>
    [TestMethod]
    public async Task ModelOfAFailedTrainingCanBeChosen()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.OnMessage = message => message.Stage == 2 ? throw new TrainerFailedException("planned") : Task.CompletedTask;
        var id = await host.StartTrainingAsync(TrainingRunTests.Create(maxTurns: 100, stages: 2));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);

        var series = await host.StartAsync(CreateSeries(id));

        await host.Store.UntilStateAsync(series, SeriesState.Completed);
    }

    [TestMethod]
    public async Task LiveRunHasItsModelUntilItsEndAlsoWithoutADatabase()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        host.Brain.Holds = _ => true;

        var run = await host.StartLiveRunAsync(CreateLiveRun(id), Seed);
        await host.Brain.UntilStartedAsync(1);
        host.Store.Available = false;
        Assert.AreEqual(1, host.Models.Loaded);
        Assert.AreEqual(new UsedModel("Mine", false), host.GetLiveRun(run).Model);
        host.Brain.Finish(new EpisodeKey(Seed, 1));

        Assert.AreEqual(LiveRunState.Completed, (await host.UntilLiveRunEndedAsync(run)).State);
        await host.Models.UntilDisposedAsync();
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.StartLiveRunAsync(CreateLiveRun(id), Seed));
        host.Brain.Holds = _ => false;
        await host.UntilLiveRunEndedAsync(host.StartLiveRun(CreateLiveRun(null), Seed + 1));
        host.Store.Available = true;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StoppedOrRemovedLiveRunDisposesItsModel(bool stops)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Brain.Holds = key => key.SeriesSeed == Seed;
        var run = await host.StartLiveRunAsync(CreateLiveRun(await TrainAsync(host)), Seed);
        await host.Brain.UntilStartedAsync(1);
        Assert.AreEqual(1, host.Models.Loaded);

        var removal = stops ? host.StopLiveRunAsync(run) : host.CancelLiveRunAsync(run);
        host.Brain.Finish(new EpisodeKey(Seed, 1));
        await removal;

        await host.Models.UntilDisposedAsync();
    }

    [TestMethod]
    public async Task DamagedModelFailsTheLiveRun()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        host.Store.SetModelFile(id, TestTrainer.BadModel);

        var ended = await host.UntilLiveRunEndedAsync(await host.StartLiveRunAsync(CreateLiveRun(id), Seed));

        Assert.AreEqual((LiveRunState.Failed, 0), (ended.State, ended.Steps));
        Assert.AreEqual(ErrorCodes.ModelUnreadable, ended.Failure!.Code);
    }

    /// <summary>With the default brain a brain that got lost on the way would not be seen.</summary>
    [TestMethod]
    [DataRow(BrainKind.GoRight)]
    [DataRow(BrainKind.TrainedModel)]
    public async Task SavedLiveRunKeepsItsBrain(BrainKind brain)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        long? model = brain == BrainKind.TrainedModel ? await TrainAsync(host) : null;
        var settings = CreateLiveRun(model) with { ActorBrain = brain };
        var run = await host.StartLiveRunAsync(settings, Seed);
        await host.UntilLiveRunEndedAsync(run);

        var saved = await host.SaveLiveRunAsync(run);

        await host.Store.UntilStateAsync(saved.Id, SeriesState.Completed);
        var series = await host.GetAsync(saved.Id);
        Assert.AreEqual(CreateSeries(model, episodes: 1).Settings with { ActorBrain = brain }, series.Settings);
        Assert.AreEqual(1, series.Recordings);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LiveRunOfADeletedModelCannotBeSavedAnyMore(bool wasSaved)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        var run = await host.StartLiveRunAsync(CreateLiveRun(id), Seed);
        await host.UntilLiveRunEndedAsync(run);
        long? series = null;
        if (wasSaved)
        {
            series = (await host.SaveLiveRunAsync(run)).Id;
            await host.Store.UntilStateAsync(series.Value, SeriesState.Completed);
        }

        await host.RenameTrainingAsync(id, "Last name");
        await host.CancelTrainingAsync(id);

        Assert.AreEqual(new UsedModel("Mine", true), host.GetLiveRun(run).Model);
        if (series is null)
        {
            var refused = await Assert.ThrowsExactlyAsync<ModelDeletedException>(() => host.SaveLiveRunAsync(run));
            Assert.AreEqual(ErrorCodes.ModelDeleted, refused.Code);
        }
        else
        {
            // Saving again answers with the series of the first time, as always.
            Assert.AreEqual(new StartedSeries(series.Value, Seed, Created: false), await host.SaveLiveRunAsync(run));
            Assert.AreEqual(new UsedModel("Last name", true), (await host.GetAsync(series.Value)).Model);
        }
    }

    /// <summary>The deletion has the lock of the commands; the start gets it afterwards and finds no model.</summary>
    [TestMethod]
    public async Task StartDuringTheDeletionOfItsModelIsRefused()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        var held = host.Store.HoldSave(save => save.RemovedTrainings.Count > 0);
        var cancel = host.CancelTrainingAsync(id);
        await held.Reached;

        var start = host.StartAsync(CreateSeries(id));
        var preset = host.SavePresetAsync(
            "a", new PresetSettings { ActorBrain = BrainKind.TrainedModel, ModelId = id, VisionRadius = Radius });
        held.Release();

        await cancel;
        await AssertRefusedAsync("ModelId", () => start);
        await AssertRefusedAsync("ModelId", () => preset);
        Assert.HasCount(1, await host.ListPresetsAsync());
    }

    [TestMethod]
    public async Task DeletionDuringTheStartOfASeriesFindsTheSeries()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await TrainAsync(host);
        host.Brain.Holds = _ => true;
        var held = host.Store.HoldSave(save => save.Series.Count > 0);
        var start = host.StartAsync(CreateSeries(id));
        await held.Reached;

        var cancel = host.CancelTrainingAsync(id);
        held.Release();

        var series = await start;
        Assert.AreSequenceEqual([series], (await Assert.ThrowsExactlyAsync<ModelInUseException>(() => cancel)).SeriesIds);
        await host.Brain.UntilStartedAsync(1);
        host.Brain.Finish(new EpisodeKey(Seed, 1));
    }

    private static StartSeriesCommand CreateSeries(long? model, int episodes = 1, int threads = 1) => new(
        new SeriesSettings
        {
            Episodes = episodes,
            Map = SeriesBrain.Map,
            MaxTurns = 1,
            ActorSpeed = 1,
            VisionRadius = Radius,
            ActorBrain = BrainKind.TrainedModel,
            ModelId = model,
            EnemyAmount = EnemyAmount.Fixed(0),
        },
        Seed,
        threads);

    /// <param name="model">Null: the default brain.</param>
    private static LiveRunSettings CreateLiveRun(long? model) => new()
    {
        Map = SeriesBrain.Map,
        MaxTurns = 1,
        ActorSpeed = 1,
        VisionRadius = Radius,
        ActorBrain = model is null ? EpisodeSetup.DefaultActorBrain : BrainKind.TrainedModel,
        ModelId = model,
    };

    private static async Task<long> TrainAsync(SeriesTestHost host)
    {
        var id = await host.StartTrainingAsync(TrainingRunTests.Create(maxTurns: 100, stages: 1) with { Name = "Mine" });
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        // The check of the new model is over, so only the players count.
        await host.Models.UntilDisposedAsync();
        return id;
    }

    /// <summary>Three episodes one after another, held back in the second one.</summary>
    private static async Task<long> StartHeldSeriesAsync(SeriesTestHost host, long model)
    {
        host.Brain.Holds = key => key.Number > 1;
        var series = await host.StartAsync(CreateSeries(model, episodes: 3));
        await host.Brain.UntilStartedAsync(2);
        return series;
    }

    private static async Task AssertRefusedAsync(string field, Func<Task> action) => Assert.AreEqual(
        field, (await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(action)).Setting);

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
