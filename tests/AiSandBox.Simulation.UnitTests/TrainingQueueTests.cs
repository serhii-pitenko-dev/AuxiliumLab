using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>One queue for series and trainings, and the commands of trainings.</summary>
[TestClass]
public sealed class TrainingQueueTests
{
    private static readonly StartTrainingCommand Short = TrainingRunTests.Create(maxTurns: 100, stages: 1);

    [TestMethod]
    public async Task SeriesAndTrainingsRunOneAfterAnotherInTheOrderOfTheirStart()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Brain.Holds = _ => true;
        var training = host.Trainer.Hold(message => message.Number == 10);
        var a = await host.StartAsync(episodes: 1, seed: 100);
        await host.Brain.UntilStartedAsync(1);
        var b = await host.StartTrainingAsync(Short);
        var c = await host.StartAsync(episodes: 1, seed: 200);

        Assert.AreEqual(
            new QueuePlace(1, new QueueHolder(QueueItemKind.Series, a, null, QueueHolderState.Running)),
            (await host.GetTrainingAsync(b)).Queue);
        Assert.AreEqual(2, (await host.GetAsync(c)).Queue!.Before);
        Assert.IsNull((await host.GetAsync(a)).Queue);
        Assert.IsEmpty(host.Trainer.Sessions);

        host.Brain.Finish(new EpisodeKey(100, 1));
        await training.Reached;
        Assert.AreEqual(
            new QueuePlace(1, new QueueHolder(QueueItemKind.Training, b, $"PPO 10x10 b0 r10 s1 #{b}", QueueHolderState.Running)),
            (await host.GetAsync(c)).Queue);
        Assert.HasCount(1, host.Brain.Started);

        // A live run does not use the queue.
        var liveRun = host.StartLiveRun(new LiveRunSettings { Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 }, 300);
        await host.Brain.UntilStartedAsync(2);
        host.Brain.Finish(new EpisodeKey(300, 1));
        await host.UntilLiveRunEndedAsync(liveRun);

        training.Release();
        await host.Brain.UntilStartedAsync(3);
        Assert.AreEqual(TrainingState.Completed, host.Store.FindTraining(b)!.State);
        host.Brain.Finish(new EpisodeKey(200, 1));
        await host.Store.UntilStateAsync(c, SeriesState.Completed);
    }

    [TestMethod]
    public async Task InterruptedSeriesHoldsTrainingsUntilStopAll()
    {
        await using var before = await TrainingRunTests.StartHostAsync();
        before.Brain.Holds = _ => true;
        var a = await before.StartAsync(episodes: 1, seed: 100);
        await before.Brain.UntilStartedAsync(1);
        var b = await before.StartTrainingAsync(Short);
        await before.StopWorkerAsync();

        await using var host = new SeriesTestHost(before: before);
        await host.StartReadyWorkerAsync();
        Assert.AreEqual(
            new QueuePlace(1, new QueueHolder(QueueItemKind.Series, a, null, QueueHolderState.Interrupted)),
            (await host.GetTrainingAsync(b)).Queue);
        Assert.IsEmpty(host.Trainer.Sessions);

        await host.StopAllAsync();
        await host.Store.UntilTrainingStateAsync(b, TrainingState.Completed);
        Assert.AreEqual(SeriesState.Stopped, host.Store.Find(a)!.State);
    }

    [TestMethod]
    [DataRow("stop")]
    [DataRow("cancel")]
    [DataRow("resume")]
    public async Task InterruptedSeriesHoldsTrainingsUntilItsOwnEnd(string command)
    {
        await using var before = await TrainingRunTests.StartHostAsync();
        before.Brain.Holds = _ => true;
        var a = await before.StartAsync(episodes: 1, seed: 100);
        await before.Brain.UntilStartedAsync(1);
        var b = await before.StartTrainingAsync(Short);
        await before.StopWorkerAsync();
        await using var host = new SeriesTestHost(before: before);
        host.Brain.Holds = _ => true;
        host.Brain.Know(100, 1);
        await host.StartReadyWorkerAsync();
        var c = await host.StartAsync(episodes: 1, seed: 200);
        Assert.AreEqual(QueueHolderState.Interrupted, (await host.GetAsync(c)).Queue!.HeldBy!.State);

        if (command == "resume")
        {
            // It keeps its place, so it runs before the training, which waits for its end.
            var started = host.Brain.Started.Count;
            await host.ResumeAsync(a);
            await host.Brain.UntilStartedAsync(started + 1);
            Assert.AreEqual(TrainingState.Queued, host.Store.FindTraining(b)!.State);
            host.Brain.Finish(new EpisodeKey(100, 1));
        }
        else
        {
            await (command == "stop" ? host.StopAsync(a) : host.CancelAsync(a));
        }

        await host.Store.UntilTrainingStateAsync(b, TrainingState.Completed);
        await host.Store.UntilStateAsync(c, SeriesState.Running);
        if (command != "stop")
        {
            return;
        }

        // Resumed after its stop it has a new place, behind the one that waits or runs.
        await host.ResumeAsync(a);
        Assert.IsGreaterThan(host.Store.Find(c)!.QueuePosition, host.Store.Find(a)!.QueuePosition);
        Assert.AreEqual(c, (await host.GetAsync(a)).Queue!.HeldBy!.Id);
    }

    // Seconds of one calculation after another: with a test per processor beside it, it would come near the limit of a wait.
    [TestMethod]
    [DoNotParallelize]
    public async Task ManyStartsAtTheSameTimeRunOneAfterAnotherInTheirOrder()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Choose = _ => ActorAction.Stay;
        var held = host.Trainer.Hold(message => message.Number == 10);
        var together = new System.Collections.Concurrent.ConcurrentBag<int>();
        var ran = new System.Collections.Concurrent.ConcurrentQueue<long>();
        host.Trainer.OnOpen = () =>
        {
            Look();
            return null;
        };
        host.Brain.OnPlay = _ => Look();
        await host.StartTrainingAsync(Short);
        await held.Reached;

        await Task.WhenAll(Enumerable.Range(1, 10).SelectMany(
            seed => new[] { host.StartAsync(episodes: 1, seed), host.StartTrainingAsync(Short) }));
        held.Release();
        await Task.WhenAll(Enumerable.Range(1, 10).Select(id => host.Store.UntilStateAsync(id, SeriesState.Completed)));
        await Task.WhenAll(Enumerable.Range(1, 11).Select(id => host.Store.UntilTrainingStateAsync(id, TrainingState.Completed)));

        Assert.HasCount(21, together);
        Assert.IsTrue(together.All(count => count == 1), string.Join(' ', together));
        Assert.AreSequenceEqual(Enumerable.Range(1, 21).Select(position => (long)position), ran);

        void Look()
        {
            var running = Enumerable.Range(1, 10).Select(id => host.Store.Find(id))
                .Where(series => series?.State == SeriesState.Running).Select(series => series!.QueuePosition)
                .Concat(Enumerable.Range(1, 11).Select(id => host.Store.FindTraining(id))
                    .Where(training => training?.State == TrainingState.Running).Select(training => training!.QueuePosition))
                .ToArray();
            together.Add(running.Length);
            ran.Enqueue(running.FirstOrDefault());
        }
    }

    [TestMethod]
    public async Task StopAllLeavesTheRunningTrainingAlone()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var held = host.Trainer.Hold(message => message.Number == 10);
        var b = await host.StartTrainingAsync(Short);
        await held.Reached;
        var c = await host.StartAsync(episodes: 1, seed: 100);
        var next = await host.StartTrainingAsync(Short);

        await host.StopAllAsync();

        Assert.AreEqual(SeriesState.Stopped, host.Store.Find(c)!.State);
        Assert.AreEqual(TrainingState.Running, host.Store.FindTraining(b)!.State);
        await host.ResumeAsync(c);
        Assert.IsGreaterThan(host.Store.FindTraining(next)!.QueuePosition, host.Store.Find(c)!.QueuePosition);
        held.Release();
        await host.Store.UntilStateAsync(c, SeriesState.Completed);
        Assert.AreEqual(TrainingState.Completed, host.Store.FindTraining(next)!.State);
    }

    [TestMethod]
    public async Task ManyStartsAtTheSameTimeGetEveryPlaceOnce()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Choose = _ => ActorAction.Stay;
        host.Brain.Holds = _ => true;
        await host.StartAsync(episodes: 1, seed: 1);

        await Task.WhenAll(Enumerable.Range(2, 10).SelectMany(
            seed => new[] { host.StartAsync(episodes: 1, seed), host.StartTrainingAsync(Short) }));

        var positions = Enumerable.Range(1, 11).Select(id => host.Store.Find(id)!.QueuePosition)
            .Concat(Enumerable.Range(1, 10).Select(id => host.Store.FindTraining(id)!.QueuePosition));
        Assert.AreSequenceEqual(Enumerable.Range(1, 21).Select(position => (long)position), positions.Order());
    }

    [TestMethod]
    public async Task RepeatedStartGetsItsTrainingAlsoWithoutTheTrainer()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var held = host.Trainer.Hold(message => message.Number == 10);
        var command = Short with { RequestKey = "key" };
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => host.StartTrainingForAnswerAsync(command)));
        await held.Reached;
        Assert.HasCount(1, answers.Where(answer => answer.Created));
        var id = answers.Select(answer => answer.Id).Distinct().Single();

        await host.RenameTrainingAsync(id, "Mine");
        host.Trainer.Status = new TrainerStatus(IsReachable: false, IsBusy: false);
        Assert.AreEqual(new StartedTraining(id, "Mine", 5, false), await host.StartTrainingForAnswerAsync(command));
        await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(() => host.StartTrainingAsync(Short));
        Assert.AreEqual(1, (await host.ListTrainingsAsync()).Total);

        host.Trainer.Status = new TrainerStatus(IsReachable: true, IsBusy: true);
        await host.CancelTrainingAsync(id);
        Assert.IsTrue((await host.StartTrainingForAnswerAsync(command)).Created);
    }

    [TestMethod]
    public async Task NamesAreUniqueIgnoringCase()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Hold(message => message.Number == 10);
        var first = await host.StartTrainingAsync(Short with { Name = "Mine" });
        await Assert.ThrowsExactlyAsync<TrainingNameTakenException>(() => host.StartTrainingAsync(Short with { Name = "MINE" }));
        var second = await host.StartTrainingAsync(Short);
        await Assert.ThrowsExactlyAsync<TrainingNameTakenException>(() => host.RenameTrainingAsync(second, "mine"));
        await host.RenameTrainingAsync(first, "mine");
        await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => host.RenameTrainingAsync(first, " "));
        await Assert.ThrowsExactlyAsync<TrainingNotFoundException>(() => host.RenameTrainingAsync(99, "x"));

        // Somebody has taken the default name of the next training.
        await host.RenameTrainingAsync(first, $"ppo 10X10 b0 r10 s1 #{second + 1}");
        Assert.AreEqual($"PPO 10x10 b0 r10 s1 #{second + 2}", (await host.StartTrainingForAnswerAsync(Short)).Name);
    }

    [TestMethod]
    public async Task ModelInUseIsNotDeleted()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        var id = await host.StartTrainingAsync(Short with { Name = "Mine" });
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        await host.SavePresetAsync(
            "With the model",
            new PresetSettings { ActorBrain = BrainKind.TrainedModel, ModelId = id, VisionRadius = 10 });
        host.Brain.Holds = _ => true;
        var series = await host.StartAsync(new StartSeriesCommand(
            new SeriesSettings
            {
                Episodes = 1,
                Map = SeriesBrain.Map,
                MaxTurns = 1,
                ActorSpeed = 1,
                VisionRadius = 10,
                ActorBrain = BrainKind.TrainedModel,
                ModelId = id,
            },
            100,
            null));
        await host.Brain.UntilStartedAsync(1);

        var refused = await Assert.ThrowsExactlyAsync<ModelInUseException>(() => host.CancelTrainingAsync(id));
        Assert.AreSequenceEqual([series], refused.SeriesIds);
        Assert.AreSequenceEqual(["With the model"], refused.PresetNames);
        Assert.IsNotNull(host.Store.FindModel(id));

        await host.StopAsync(series);
        await host.DeletePresetAsync((await host.ListPresetsAsync()).Single(preset => preset.Settings.ModelId == id).Id);
        await Assert.ThrowsExactlyAsync<ModelInUseException>(() => host.CancelTrainingAsync(id));
        host.Brain.Holds = _ => false;
        await host.ResumeAsync(series);
        await host.Store.UntilStateAsync(series, SeriesState.Completed);

        await host.CancelTrainingAsync(id);
        Assert.IsNull(host.Store.FindTraining(id));
        var ended = host.Store.Find(series)!;
        Assert.AreEqual((id, "Mine"), (ended.Settings.ModelId, ended.DeletedModelName));
    }
}
