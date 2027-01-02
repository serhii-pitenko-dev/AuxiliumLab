using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Start, stop and delete of an experiment (spec 0022, requirements 9 to 13).</summary>
[TestClass]
public sealed class ExperimentCommandTests
{
    private static readonly StartTrainingCommand Short = TrainingRunTests.Create(maxTurns: 100, stages: 1);

    [TestMethod]
    public async Task VariantsAreOrdinaryTrainingsInTheirOrder()
    {
        await using var host = await StartHeldHostAsync();
        var started = await host.StartExperimentAsync(Create(3) with { Name = "Mine" });
        var behind = await host.StartTrainingAsync(Short);

        Assert.AreEqual(new StartedExperiment(1, "Mine", 5, true), started);
        var experiment = host.Store.FindExperiment(1)!;
        Assert.AreEqual((3, null), (experiment.VariantCount, experiment.RequestKey));
        Assert.AreSequenceEqual([VaryingSetting.ExitReward], experiment.VaryingSettings);
        var variants = host.Store.GetVariants(1);
        Assert.AreSequenceEqual(
            [(1, "Mine v1", 1m), (2, "Mine v2", 2m), (3, "Mine v3", 3m)],
            variants.Select(item => (item.Variant!.Value, item.Name, item.Settings.ExitReward!.Value)));
        Assert.IsTrue(variants.All(item => item.State == TrainingState.Queued && item.Seed == 5
            && item.Settings == Short.Settings with { ExitReward = item.Variant }));
        Assert.IsTrue(variants.All(item => item.Stages.Select(stage => stage.Settings).SequenceEqual(Short.Stages!)));
        Assert.AreSequenceEqual([2L, 3L, 4L, 5L], variants.Append(host.Store.FindTraining(behind)!).Select(item => item.QueuePosition));
        Assert.IsTrue(variants.Zip(variants.Skip(1)).All(pair => pair.First.Id < pair.Second.Id));
        var single = host.Store.FindTraining(behind)!;
        Assert.AreEqual((null, null), (single.ExperimentId, single.Variant));
    }

    /// <summary>AC-5, for both sides, and AC-11: a model that cannot be chosen.</summary>
    [TestMethod]
    [DataRow(ActorSide.Hero)]
    [DataRow(ActorSide.Enemy)]
    public async Task VariantsGetTheRadiusOfTheirModel(ActorSide side)
    {
        await using var host = new SeriesTestHost(decisions: new DelegateDecisionService(observation =>
            ValueTask.FromResult<IReadOnlyList<ActorDecision>>([new ActorDecision(observation.ActorId, ActorAction.Stay)])));
        await host.StartReadyWorkerAsync();
        host.Trainer.Choose = _ => ActorAction.Stay;
        var learns = side == ActorSide.Hero ? LearningMode.Hero : LearningMode.Enemies;
        var (first, second, other) = (await TrainAsync(learns, 3), await TrainAsync(learns, 5), await TrainAsync(
            side == ActorSide.Hero ? LearningMode.Enemies : LearningMode.Hero, 4));
        host.Trainer.Hold(_ => true);
        var command = CreateWithBrains([null, first, second]);

        var id = (await host.StartExperimentAsync(command)).Id;

        Assert.AreSequenceEqual([7, 3, 5], host.Store.GetVariants(id).Select(item => item.Settings.GetVisionRadius(side)));
        foreach (var wrong in new[] { other, 99 })
        {
            var thrown = await Assert.ThrowsExactlyAsync<InvalidExperimentException>(
                () => host.StartExperimentAsync(CreateWithBrains([null, wrong, first, wrong])));
            Assert.AreEqual(side == ActorSide.Hero ? "ModelId" : "Enemies.ModelId", thrown.Errors.Single().Setting);
            Assert.AreSequenceEqual([2, 4], thrown.Errors.Single().Variants);
        }

        Assert.IsNull(host.Store.FindExperiment(id + 1));

        async Task<long> TrainAsync(LearningMode mode, int radius)
        {
            var settings = TrainingDefaults.Get(mode, mode == LearningMode.Enemies ? 1 : 0) with { VisionRadius = radius };
            settings = settings with { Enemies = settings.Enemies with { VisionRadius = radius } };
            var training = await host.StartTrainingAsync(new StartTrainingCommand(
                settings, 1, [new(10, 10, 100, 100, settings.HasEnemies)]));
            await host.Store.UntilTrainingStateAsync(training, TrainingState.Completed);
            return training;
        }

        StartExperimentCommand CreateWithBrains(long?[] models)
        {
            var common = TrainingDefaults.Get(side == ActorSide.Hero ? LearningMode.Enemies : LearningMode.Hero, 1);
            return new StartExperimentCommand(
                [
                    .. models.Select(model => new ExperimentVariant(
                        side == ActorSide.Hero
                            ? common with
                            {
                                VisionRadius = 7,
                                ActorBrain = model is null ? BrainKind.Random : BrainKind.TrainedModel,
                                ModelId = model,
                            }
                            : common with
                            {
                                Enemies = common.Enemies with
                                {
                                    VisionRadius = 7,
                                    Brain = model is null ? BrainKind.Random : BrainKind.TrainedModel,
                                    ModelId = model,
                                },
                            },
                        UseRadiusOfModel: model is not null)),
                ],
                [side == ActorSide.Hero ? VaryingSetting.ActorBrain : VaryingSetting.EnemyBrain],
                5,
                [new(10, 10, 100, 100, true)]);
        }
    }

    [TestMethod]
    public async Task RefusedStartSavesNothing()
    {
        await using var host = await StartHeldHostAsync();
        var taken = await host.StartTrainingAsync(Short with { Name = "mine V3" });
        var saves = host.Store.Saves.Count;

        var name = await Assert.ThrowsExactlyAsync<ExperimentNameTakenException>(
            () => host.StartExperimentAsync(Create(3) with { Name = "Mine" }));
        Assert.AreEqual(("Mine v3", true), (name.Name, name.IsOfTraining));
        host.Trainer.Status = new TrainerStatus(IsReachable: false, IsBusy: false);
        await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(() => host.StartExperimentAsync(Create(3)));
        await Assert.ThrowsExactlyAsync<InvalidExperimentException>(() => host.StartExperimentAsync(Create(11)));
        host.Trainer.Status = new TrainerStatus(IsReachable: true, IsBusy: true);
        Assert.HasCount(saves, host.Store.Saves);

        await host.RenameTrainingAsync(taken, "Other");
        await host.StartExperimentAsync(Create(3) with { Name = "Mine" });
        name = await Assert.ThrowsExactlyAsync<ExperimentNameTakenException>(
            () => host.StartExperimentAsync(Create(3) with { Name = "MINE" }));
        Assert.AreEqual(("MINE", false), (name.Name, name.IsOfTraining));

        host.Store.RejectsSave = _ => true;
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => host.StartExperimentAsync(Create(3)));
        Assert.AreEqual(4, (await host.ListTrainingsAsync()).Total);
    }

    [TestMethod]
    public async Task AutomaticNameTakesTheNextNumberWhenOneIsTaken()
    {
        await using var host = await StartHeldHostAsync();
        host.Store.SetLastExperimentId(11);
        await host.StartTrainingAsync(Short with { Name = "ppo 10x10 B0 r10 s1 #12 v2" });
        await host.StartExperimentAsync(Create(2) with { Name = "PPO 10x10 b0 r10 s1 #14" });

        Assert.AreEqual(
            new StartedExperiment(13, "PPO 10x10 b0 r10 s1 #13", 5, true), await host.StartExperimentAsync(Create(2)));
        Assert.AreEqual(
            new StartedExperiment(15, "PPO 10x10 b0 r10 s1 #15", 5, true), await host.StartExperimentAsync(Create(2)));
    }

    [TestMethod]
    public async Task RepeatedStartGetsItsExperiment()
    {
        await using var host = await StartHeldHostAsync();
        var command = Create(3) with { RequestKey = "key", Name = "Mine" };
        await host.StartTrainingAsync(Short with { RequestKey = "key" });
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => host.StartExperimentAsync(command)));
        Assert.HasCount(1, answers.Where(answer => answer.Created));
        var id = answers.Select(answer => answer.Id).Distinct().Single();
        var variants = host.Store.GetVariants(id);

        await host.RenameTrainingAsync(variants[0].Id, "Another");
        await host.CancelTrainingAsync(variants[1].Id);
        await host.CancelTrainingAsync(variants[0].Id);
        host.Trainer.Status = new TrainerStatus(IsReachable: false, IsBusy: false);
        Assert.AreEqual(new StartedExperiment(id, "Mine", 5, false), await host.StartExperimentAsync(command));
        Assert.AreSequenceEqual([3], host.Store.GetVariants(id).Select(item => item.Variant));

        host.Trainer.Status = new TrainerStatus(IsReachable: true, IsBusy: true);
        await host.DeleteExperimentAsync(id);
        Assert.IsTrue((await host.StartExperimentAsync(command)).Created);
    }

    /// <summary>AC-12: the first is saved while the second waits for the trainer, which is off then.</summary>
    [TestMethod]
    public async Task RepeatedStartLooksAgainBeforeTheTrainerIsBlamed()
    {
        await using var host = await StartHeldHostAsync();
        var command = Create(2) with { RequestKey = "key" };
        var (asked, answer) = (new TaskCompletionSource(), new TaskCompletionSource());
        host.Trainer.OnStatus = () =>
        {
            asked.SetResult();
            return answer.Task;
        };
        var second = host.StartExperimentAsync(command);
        await asked.Task;
        host.Trainer.OnStatus = () => Task.CompletedTask;
        var first = await host.StartExperimentAsync(command);
        host.Trainer.Status = new TrainerStatus(IsReachable: false, IsBusy: false);
        answer.SetResult();

        Assert.AreEqual(first with { Created = false }, await second);
    }

    /// <summary>The save of the first is given up, and committed only after the second has looked.</summary>
    [TestMethod]
    [DataRow("key")]
    [DataRow(null)]
    public async Task StartThatIsSavedLateIsFoundByTheNextOne(string? key)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var command = Create(2) with { RequestKey = key, Name = "Mine" };
        var late = host.Store.HoldSave(save => save.Trainings.Count == 2);
        var first = host.StartExperimentAsync(command);
        await late.Reached;
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => first);
        await host.Log.UntilAsync(LogLevel.Warning, "database is back");

        // So that nothing of it runs as soon as it is there.
        host.Trainer.Hold(_ => true);
        var own = host.Store.HoldSave(save => save.Trainings.Count == 2 && save.Has(TrainingState.Queued));
        var second = host.StartExperimentAsync(command);
        await own.Reached;
        late.Release();
        await host.Watch.UntilAsync(() => host.Store.FindExperiment(1) is not null, "the first is saved");
        own.Release();

        if (key is null)
        {
            Assert.AreEqual("Mine", (await Assert.ThrowsExactlyAsync<ExperimentNameTakenException>(() => second)).Name);
        }
        else
        {
            Assert.AreEqual(new StartedExperiment(1, "Mine", 5, false), await second);
        }

        Assert.AreEqual(2, (await host.ListTrainingsAsync()).Total);
    }

    /// <summary>AC-16: 1 completed, 2 failed, 3 running, 4 waiting.</summary>
    [TestMethod]
    public async Task StopDeletesWhatWaitsOrRuns()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var running = HoldThird(host);
        var id = (await host.StartExperimentAsync(Create(4))).Id;
        await running.Reached;
        var next = await host.StartTrainingAsync(Short);
        var before = host.Store.GetVariants(id);

        await host.StopExperimentAsync(id);
        await host.Store.UntilTrainingStateAsync(next, TrainingState.Completed);

        var after = host.Store.GetVariants(id);
        Assert.AreSequenceEqual(
            [(1, TrainingState.Completed), (2, TrainingState.Failed)], after.Select(item => (item.Variant!.Value, item.State)));
        Assert.AreSequenceEqual(before.Take(2).Select(item => item.Revision), after.Select(item => item.Revision));
        Assert.IsNotNull(host.Store.FindModel(before[0].Id));
        Assert.HasCount(4, host.Trainer.Sessions, "The fourth is the training behind the experiment.");

        // The waiting one alone in the first transaction, before the run was ended.
        Assert.AreSequenceEqual(
            [$"{before[3].Id}", $"{before[2].Id}"],
            host.Store.Saves.Where(save => save.RemovedTrainings.Count > 0).Select(save => string.Join(' ', save.RemovedTrainings)));

        // Nothing waits or runs any more.
        await host.StopExperimentAsync(id);
        Assert.HasCount(2, host.Store.GetVariants(id));
        await Assert.ThrowsExactlyAsync<ExperimentNotFoundException>(() => host.StopExperimentAsync(99));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WithoutAnEndedVariantTheExperimentGoesToo(bool oneRuns)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var held = host.Trainer.Hold(message => message.Number == 10);
        var ahead = oneRuns ? 0 : await host.StartTrainingAsync(Short);
        var id = (await host.StartExperimentAsync(Create(3))).Id;
        await held.Reached;

        await host.StopExperimentAsync(id);

        Assert.IsNull(host.Store.FindExperiment(id));
        Assert.IsEmpty(host.Store.GetVariants(id));
        Assert.AreEqual(oneRuns ? 0 : 1, (await host.ListTrainingsAsync()).Total);
        Assert.AreEqual(oneRuns ? null : TrainingState.Running, host.Store.FindTraining(ahead)?.State);
    }

    /// <summary>AC-16 and AC-17: it is completed between the two steps. The stop keeps it, the deletion does not.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task VariantThatEndsByItselfIsKeptOnlyByTheStop(bool deletes)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var last = host.Store.HoldSave(save => save.Has(TrainingState.Completed));
        var id = (await host.StartExperimentAsync(Create(2))).Id;
        await last.Reached;
        var variants = host.Store.GetVariants(id);

        var command = deletes ? host.DeleteExperimentAsync(id) : host.StopExperimentAsync(id);
        await host.Watch.UntilAsync(() => host.Store.FindTraining(variants[1].Id) is null, "the waiting one is deleted");
        Assert.IsFalse(command.IsCompleted);
        last.Release();
        await command;

        Assert.AreEqual(deletes ? null : TrainingState.Completed, host.Store.FindTraining(variants[0].Id)?.State);
        Assert.AreEqual(deletes, host.Store.FindModel(variants[0].Id) is null);
        Assert.AreEqual(deletes, host.Store.FindExperiment(id) is null);
    }

    [TestMethod]
    public async Task DeletionTakesEverythingInEveryState()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var running = HoldThird(host);
        var id = (await host.StartExperimentAsync(Create(4))).Id;
        await running.Reached;
        var variants = host.Store.GetVariants(id);
        var series = await host.StartAsync(Play(variants[0].Id, 100));

        // The series waits with the model of the first one.
        var inUse = await Assert.ThrowsExactlyAsync<ExperimentInUseException>(() => host.DeleteExperimentAsync(id));
        Assert.AreSequenceEqual([series], inUse.Variants.Single().SeriesIds);
        await host.CancelAsync(series);
        await host.DeleteExperimentAsync(id);

        Assert.IsNull(host.Store.FindExperiment(id));
        Assert.AreEqual(0, (await host.ListTrainingsAsync()).Total);
        Assert.IsTrue(variants.All(item => host.Store.FindModel(item.Id) is null && host.Store.GetPoints(item.Id).Count == 0));
        await Assert.ThrowsExactlyAsync<ExperimentNotFoundException>(() => host.DeleteExperimentAsync(id));
    }

    /// <summary>AC-17: nothing is deleted, and the running one goes on.</summary>
    [TestMethod]
    public async Task ModelsInUseRefuseTheWholeDeletion()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var running = host.Trainer.Hold(message => host.Trainer.Sessions.Count == 3 && message.Number == 50);
        var id = (await host.StartExperimentAsync(Create(4))).Id;
        await running.Reached;
        var variants = host.Store.GetVariants(id);
        await host.SavePresetAsync(
            "With 1", new PresetSettings { ActorBrain = BrainKind.TrainedModel, ModelId = variants[0].Id, VisionRadius = 10 });
        var series = await host.StartAsync(Play(variants[1].Id, 100));
        var training = await host.StartTrainingAsync(new StartTrainingCommand(
            TrainingDefaults.Get(LearningMode.Enemies, 1) with { ActorBrain = BrainKind.TrainedModel, ModelId = variants[1].Id },
            1,
            [new(10, 10, 100, 100, true)],
            "Against 2",
            UseRadiusOfModel: true));

        var refused = await Assert.ThrowsExactlyAsync<ExperimentInUseException>(() => host.DeleteExperimentAsync(id));

        Assert.AreEqual(
            $"1 {variants[0].Id} {variants[0].Name}:  | With 1 | ; 2 {variants[1].Id} {variants[1].Name}: {series} |  | Against 2",
            string.Join("; ", refused.Variants.Select(item => $"{item.Variant} {item.TrainingId} {item.Name}: "
                + $"{string.Join(' ', item.SeriesIds)} | {string.Join(' ', item.PresetNames)} | {string.Join(' ', item.TrainingNames)}")));
        Assert.HasCount(4, host.Store.GetVariants(id));
        await host.CancelTrainingAsync(training);
        running.Release();
        await host.Store.UntilTrainingStateAsync(variants[3].Id, TrainingState.Completed);
        Assert.AreEqual(TrainingState.Completed, host.Store.FindTraining(variants[2].Id)!.State);
    }

    /// <summary>Requirement 13: it ends by itself, and a preset with its model is saved before it is deleted.</summary>
    [TestMethod]
    public async Task VariantThatIsTakenIntoUseStaysAsTheOnlyOne()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var last = host.Store.HoldSave(save => save.Has(TrainingState.Completed));
        var id = (await host.StartExperimentAsync(Create(3))).Id;
        await last.Reached;
        var variants = host.Store.GetVariants(id);
        host.Trainer.OnClose = () => host.SavePresetAsync(
            "In time", new PresetSettings { ActorBrain = BrainKind.TrainedModel, ModelId = variants[0].Id, VisionRadius = 10 });

        var delete = host.DeleteExperimentAsync(id);
        await host.Watch.UntilAsync(() => host.Store.GetVariants(id).Count == 1, "the waiting ones are deleted");
        last.Release();
        var partly = await Assert.ThrowsExactlyAsync<ExperimentPartlyDeletedException>(() => delete);

        Assert.AreEqual((variants[0].Id, 1), (partly.Left.TrainingId, partly.Left.Variant));
        Assert.AreSequenceEqual(["In time"], partly.Left.PresetNames);
        Assert.AreEqual(TrainingState.Completed, host.Store.GetVariants(id).Single().State);
        Assert.IsNotNull(host.Store.FindExperiment(id));
    }

    /// <summary>AC-18: also for what has ended with the models, and for a live run.</summary>
    [TestMethod]
    public async Task DeletionKeepsTheLastNamesForOthers()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = (await host.StartExperimentAsync(Create(2))).Id;
        var variants = host.Store.GetVariants(id);
        await host.Store.UntilTrainingStateAsync(variants[1].Id, TrainingState.Completed);
        var series = await Task.WhenAll(variants.Select((item, index) => host.StartAsync(Play(item.Id, 100 + index))));
        await Task.WhenAll(series.Select(item => host.Store.UntilStateAsync(item, SeriesState.Completed)));
        await host.RenameTrainingAsync(variants[1].Id, "Renamed");
        var live = await host.StartLiveRunAsync(
            new LiveRunSettings
            {
                Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1, VisionRadius = 10, ActorBrain = BrainKind.TrainedModel,
                ModelId = variants[0].Id,
            },
            300);
        await host.UntilLiveRunEndedAsync(live);

        await host.DeleteExperimentAsync(id);

        Assert.AreSequenceEqual([variants[0].Name, "Renamed"], series.Select(item => host.Store.Find(item)!.DeletedModelName));
        await Assert.ThrowsExactlyAsync<ModelDeletedException>(() => host.SaveLiveRunAsync(live));
    }

    [TestMethod]
    public async Task ExperimentIsDeletedWithItsLastTraining()
    {
        await using var host = await StartHeldHostAsync();
        var id = (await host.StartExperimentAsync(Create(3))).Id;
        var variants = host.Store.GetVariants(id);

        await host.CancelTrainingAsync(variants[1].Id);
        Assert.AreSequenceEqual([1, 3], host.Store.GetVariants(id).Select(item => item.Variant));
        Assert.AreEqual(3, host.Store.FindExperiment(id)!.VariantCount);

        await Task.WhenAll(host.CancelTrainingAsync(variants[0].Id), host.CancelTrainingAsync(variants[2].Id));
        Assert.IsNull(host.Store.FindExperiment(id));
    }

    /// <summary>
    /// The first step is saved, and the database is lost before the second one has changed anything. Here no run is ended, because
    /// the training is saved as running without one; so only the first step says that something was changed.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LossAfterTheFirstStepIsNotReportedAsUnchanged(bool deletes)
    {
        await using var host = await StartHeldHostAsync();
        var id = (await host.StartExperimentAsync(Create(3))).Id;
        host.Store.StartWithoutRun(host.Store.GetVariants(id)[0].Id);
        host.Store.RejectsSave = save =>
        {
            // This one is still saved.
            host.Store.Available = save.RemovedTrainings.Count == 0;
            return false;
        };

        await Assert.ThrowsExactlyAsync<DatabaseLostException>(
            () => deletes ? host.DeleteExperimentAsync(id) : host.StopExperimentAsync(id));

        Assert.AreSequenceEqual([1], host.Store.GetVariants(id).Select(item => item.Variant));
        host.Store.RejectsSave = _ => false;
        host.Store.Available = true;
    }

    /// <summary>Before the first step is saved nothing was changed, and that is what the answer says.</summary>
    [TestMethod]
    public async Task LossBeforeTheFirstStepIsReportedAsUnchanged()
    {
        await using var host = await StartHeldHostAsync();
        var id = (await host.StartExperimentAsync(Create(3))).Id;
        host.Store.Available = false;

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.DeleteExperimentAsync(id));

        host.Store.Available = true;
        Assert.HasCount(3, host.Store.GetVariants(id));
    }

    /// <summary>The variants get 1, 2, 3... for the exit.</summary>
    private static StartExperimentCommand Create(int variants) => new(
        [.. Enumerable.Range(1, variants).Select(number => new ExperimentVariant(Short.Settings with { ExitReward = number }))],
        [VaryingSetting.ExitReward],
        Short.Seed,
        Short.Stages);

    /// <summary>A series that runs for the whole test, so everything that is started waits.</summary>
    private static async Task<SeriesTestHost> StartHeldHostAsync()
    {
        var host = await TrainingRunTests.StartHostAsync();
        host.Brain.Holds = _ => true;
        await host.StartAsync(episodes: 1, seed: 999);
        await host.Brain.UntilStartedAsync(1);
        return host;
    }

    /// <summary>The second training fails, and the third one waits for the test.</summary>
    private static HeldAccess HoldThird(SeriesTestHost host)
    {
        var held = host.Trainer.Hold(message => host.Trainer.Sessions.Count == 3 && message.Number == 50);
        var hold = host.Trainer.OnMessage;
        host.Trainer.OnMessage = message => host.Trainer.Sessions.Count == 2 && message.Number == 50
            ? throw new TrainerFailedException("planned")
            : hold(message);
        return held;
    }

    private static StartSeriesCommand Play(long modelId, long seed) => new(
        new SeriesSettings
        {
            Episodes = 1,
            Map = SeriesBrain.Map,
            MaxTurns = 1,
            ActorSpeed = 1,
            VisionRadius = 10,
            ActorBrain = BrainKind.TrainedModel,
            ModelId = modelId,
        },
        seed,
        null);
}
