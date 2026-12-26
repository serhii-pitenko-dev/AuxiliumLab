using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The games in step with a trainer, what is saved of them, and every end of a run.</summary>
[TestClass]
public sealed class TrainingRunTests
{
    /// <summary>One game of 8,193 steps in a rollout; an episode that only stays has 2,731 steps.</summary>
    private static readonly StartTrainingCommand OneGame = Create(maxTurns: 2731, stages: 1);

    [TestMethod]
    public async Task EveryMessageHasTheStepOfEveryGameInTheirOrder()
    {
        await using var host = await StartHostAsync();
        host.Trainer.KeepsMessages = true;

        // Three games of 5,400 steps; the second one never finds the exit in its 1,800 steps.
        host.Trainer.Choose = turn => turn.Game == 1 ? ActorAction.Stay : TestTrainer.GoToExit(turn);
        var id = await host.StartTrainingAsync(Create(maxTurns: 1800, stages: 1));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var session = host.Trainer.Sessions.Single();
        var start = session.Request;
        Assert.AreEqual((5L, ModelInputVersion.WithoutEnemies, 0), (start.Seed, start.InputVersion, start.LearningsPerPhase));
        Assert.AreSequenceEqual([new LearningSide(ActorSide.Hero, TestModelInputs.Size)], start.Sides);
        Assert.AreEqual(new TrainerStage(3, 3 * 5400, 3 * 5400), session.Stages.Single());
        await host.Trainer.UntilClosedAsync();
        var messages = session.Messages;
        Assert.HasCount(5401, messages);
        Assert.IsEmpty(messages[0].Completed);
        Assert.IsTrue(messages[^1].FinishesStage);

        long ended = 0;
        for (var number = 1; number < messages.Count; number++)
        {
            var (before, message) = (messages[number - 1], messages[number]);
            Assert.AreSequenceEqual([0, 1, 2], message.Completed.Select(decision => decision.Game));
            Assert.AreSequenceEqual([0, 1, 2], message.Deciders.Select(actor => actor.Game));
            Assert.IsTrue(message.Deciders.All(
                actor => actor.Side == ActorSide.Hero && actor.Input.Length == TestModelInputs.Size));
            for (var game = 0; game < 3; game++)
            {
                var (inputBefore, input) = (before.Deciders[game].Input.ToArray(), message.Deciders[game].Input.ToArray());
                var (_, actor, reward, hasEnded) = message.Completed[game];
                Assert.AreEqual(before.Deciders[game].ActorId, actor);
                if (!hasEnded)
                {
                    Assert.AreEqual(inputBefore[5] + 1, input[5], "The episode goes on.");
                    Assert.AreEqual(-1f / 1800, reward);
                    continue;
                }

                // The end of the old episode and the start of the next one in the same message.
                ended++;
                Assert.AreEqual(1, input[5]);
                if (game == 1)
                {
                    Assert.AreEqual((1800f, 1f), (inputBefore[5], inputBefore[2]), "The last step of the last turn.");
                    Assert.AreEqual(-1f / 1800, reward);
                }
                else
                {
                    Assert.AreEqual(1, Math.Max(Math.Abs(inputBefore[3]), Math.Abs(inputBefore[4])), "Next to the exit.");
                    Assert.AreEqual(1 - (1f / 1800), reward, 0.00001f);
                }
            }
        }

        var stage = host.Store.FindTraining(id)!.Stages.Single();
        Assert.AreEqual((ended, 1000), (stage.Episodes, stage.LatestEpisodes));
    }

    /// <summary>With the same actions the maps are the same in the same order, also when games end in the same step.</summary>
    [TestMethod]
    public async Task SameSeedGivesTheSameMessages()
    {
        var all = new List<IReadOnlyList<TestTrainer.Message>>();
        for (var run = 0; run < 2; run++)
        {
            await using var host = await StartHostAsync();
            host.Trainer.KeepsMessages = true;
            var id = await host.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
            await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
            all.Add(host.Trainer.Sessions.Single().Messages);

            // All numbers are used once and in their order, through both stages, and none again after a dropped episode.
            var seeds = host.Log.Entries
                .Where(entry => entry.Message.StartsWith("Episode started", StringComparison.Ordinal))
                .Select(entry => entry.Message.Split(' ')[3].TrimEnd(','))
                .ToList();
            Assert.AreSequenceEqual(
                Enumerable.Range(1, seeds.Count).Select(number => $"{EpisodeSeed.DeriveForTraining(5, number)}"), seeds);
        }

        Assert.IsTrue(
            all[0].Any(message => message.Completed.Count(decision => decision.Ended) > 1), "Games end in the same step.");
        Assert.HasCount(all[0].Count, all[1]);
        foreach (var (first, second) in all[0].Zip(all[1]))
        {
            Assert.AreSequenceEqual(first.Completed, second.Completed);
            Assert.AreSequenceEqual(first.Deciders.Select(Describe), second.Deciders.Select(Describe));
        }

        static string Describe(DecidingActor actor) =>
            $"{actor.Game} {actor.ActorId} {actor.Side}: {string.Join(' ', actor.Input.ToArray())}";
    }

    // As ManyStartsAtTheSameTimeRunOneAfterAnotherInTheirOrder: a long calculation.
    [TestMethod]
    [DoNotParallelize]
    public async Task ProgressIsSavedAfterEveryRolloutAndTheModelWithTheResult()
    {
        await using var host = await StartHostAsync();
        host.Trainer.Choose = _ => ActorAction.Stay;
        var held = host.Trainer.Hold(message => message.Number == 8193);

        // Three lost episodes in a rollout, so 34 rollouts for 100 episodes.
        var id = await host.StartTrainingAsync(OneGame);
        await held.Reached;

        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual((TrainingState.Running, false), (progress.State, progress.HasUsableModel));
        Assert.AreEqual("2.16.0", progress.Trainer!.Versions["torch"]);
        var stage = progress.Stages.Single();
        Assert.AreEqual((TrainingStageState.Running, 3L, 0.0, null), (stage.State, stage.Episodes, stage.FoundExitRate, stage.AverageWonSteps));
        Assert.IsNull(host.Store.FindModel(id));

        host.Clock.Advance(TimeSpan.FromSeconds(10));
        held.Release();
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        progress = await host.GetTrainingAsync(id);
        stage = progress.Stages.Single();
        Assert.AreEqual((TrainingStageState.NotReached, 102L, 10L), (stage.State, stage.Episodes, stage.RunningSeconds));
        Assert.IsTrue(progress.HasUsableModel);
        var model = host.Store.FindModel(id)!;
        Assert.AreEqual((1, ModelInputVersion.WithoutEnemies), (model.Stage, model.InputVersion));
        Assert.HasCount(1, host.Store.Saves.Where(save => save.Model is not null));
        Assert.IsTrue(host.Store.Saves.Single(save => save.Model is not null).Has(TrainingState.Completed));
        Assert.AreEqual(0, host.Models.Loaded);
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, "ended: NotReached, 102 episodes"));
        Assert.IsTrue(host.Log.Entries.Where(entry => entry.Message.StartsWith("Episode ", StringComparison.Ordinal))
            .All(entry => Equals(entry.Scope["TrainingId"], id)));
    }

    [TestMethod]
    [DataRow("text", TrainingFailureReason.TrainerFailed)]
    [DataRow("broken", TrainingFailureReason.TrainerFailed)]
    [DataRow("model", TrainingFailureReason.TrainerFailed)]
    [DataRow("engine", TrainingFailureReason.EngineFailed)]
    public async Task FailureKeepsTheStageBeforeAndTheQueueGoesOn(string fault, TrainingFailureReason reason)
    {
        await using var host = await StartHostAsync();
        host.Trainer.OnMessage = message => message is { Stage: 2, Number: 50 }
            ? fault switch
            {
                "text" => throw new TrainerFailedException("it reported an error", new string('a', 6000) + new string('b', 4000)),
                "broken" => throw new TrainerFailedException("the connection broke"),
                _ => Task.CompletedTask,
            }
            : Task.CompletedTask;
        host.Trainer.GetModel = stage => fault == "model" && stage == 2 ? TestTrainer.BadModel : [(byte)stage];
        host.Trainer.Choose = turn =>
            fault == "engine" && turn.Stage == 2 ? (ActorAction)99 : TestTrainer.GoToExit(turn);
        var id = await host.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
        var series = await host.StartAsync(episodes: 1, seed: 9);
        await host.Store.UntilStateAsync(series, SeriesState.Completed);

        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual(TrainingState.Failed, progress.State);
        var failure = progress.Failure!;
        Assert.AreEqual((reason, 2, progress.Stages[1].Episodes), (failure.Reason, failure.Stage, failure.Episodes));
        Assert.AreEqual(fault == "text" ? new string('b', 4000) : null, failure.TrainerText);
        Assert.HasCount(32, failure.TraceId!);
        Assert.AreSequenceEqual(
            [TrainingStageState.Reached, TrainingStageState.Running], progress.Stages.Select(stage => stage.State));
        Assert.AreEqual(1, host.Store.FindModel(id)!.Stage);
        Assert.AreEqual(new ModelSummary(id, progress.Name, ActorSide.Hero, 10, SeesEnemies: false, TrainingFailed: true), (await host.ListModelsAsync()).Single());
        Assert.IsTrue(host.Trainer.Sessions.Single().IsDisposed);
        var error = host.Log.Entries.Single(entry => entry.Level == LogLevel.Error);
        Assert.IsNotNull(error.Exception);
        Assert.AreEqual(fault == "text", error.Message.Contains("bbbb", StringComparison.Ordinal));
        Assert.DoesNotContain("bbbb", error.Exception.ToString());
    }

    [TestMethod]
    public async Task TrainerIsWaitedForUpToOneMinute()
    {
        await using var host = await StartHostAsync();
        var tries = 0;
        host.Trainer.OnOpen = () =>
        {
            tries++;
            return new TrainerNotAvailableException("planned");
        };
        var id = await host.StartTrainingAsync(OneGame);
        for (var second = 0; second < 60; second++)
        {
            await host.Clock.UntilTimerAsync(TrainingRun.TrainerRetryInterval);
            Assert.AreEqual(TrainingState.Running, host.Store.FindTraining(id)!.State);
            host.Clock.Advance(TrainingRun.TrainerRetryInterval);
        }

        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);
        Assert.AreEqual(61, tries);
        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual(TrainingFailureReason.TrainerNotAvailable, progress.Failure!.Reason);
        Assert.IsNull(progress.Failure.Stage);
        Assert.IsFalse(progress.HasUsableModel);
        Assert.IsEmpty(await host.ListModelsAsync());
    }

    [TestMethod]
    public async Task TrainerThatComesBackWithinTheMinuteIsUsed()
    {
        await using var host = await StartHostAsync();
        var tries = 0;
        host.Trainer.OnOpen = () => ++tries < 3 ? new TrainerNotAvailableException("planned") : null;
        var id = await host.StartTrainingAsync(OneGame);
        for (var second = 0; second < 2; second++)
        {
            await host.Clock.UntilTimerAsync(TrainingRun.TrainerRetryInterval);
            host.Clock.Advance(TrainingRun.TrainerRetryInterval);
        }

        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
    }

    [TestMethod]
    public async Task CancelEndsTheExchangeAndDeletesEverything()
    {
        await using var host = await StartHostAsync();
        var held = host.Trainer.Hold(message => message is { Stage: 2, Number: 50 });
        var id = await host.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
        await held.Reached;
        Assert.IsNotNull(host.Store.FindModel(id));

        await host.CancelTrainingAsync(id);

        Assert.IsTrue(host.Trainer.Sessions.Single().IsDisposed);
        Assert.IsNull(host.Store.FindTraining(id));
        Assert.IsNull(host.Store.FindModel(id));
        await Assert.ThrowsExactlyAsync<TrainingNotFoundException>(() => host.GetTrainingAsync(id));
        await Assert.ThrowsExactlyAsync<TrainingNotFoundException>(() => host.CancelTrainingAsync(id));
        await host.Watch.UntilAsync(() => host.Store.OpenUnits == 0, "no save is open");
        var saves = host.Store.Saves;
        Assert.AreSequenceEqual([id], saves.Last(save => save.Trainings.Count + save.RemovedTrainings.Count > 0).RemovedTrainings);
        Assert.IsEmpty(host.Log.Find(LogLevel.Error, ""));
        Assert.HasCount(
            host.Log.Find(LogLevel.Debug, "Episode started").Count,
            [.. host.Log.Find(LogLevel.Debug, "Episode finished"), .. host.Log.Find(LogLevel.Debug, "Episode cancelled")]);
    }

    [TestMethod]
    public async Task CancelDuringTheSaveOfAStageWaitsForItAndThenDeletes()
    {
        await using var host = await StartHostAsync();
        var save = host.Store.HoldSave(item => item.Model is not null);
        var id = await host.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
        await save.Reached;

        var cancel = host.CancelTrainingAsync(id);
        Assert.IsFalse(cancel.IsCompleted);
        save.Release();
        await cancel;

        Assert.IsNull(host.Store.FindTraining(id));
        Assert.IsNull(host.Store.FindModel(id));
        Assert.HasCount(1, host.Trainer.Sessions.Single().Stages);
    }

    [TestMethod]
    public async Task ShutdownLeavesATrainingThatTheNextStartMakesFailed()
    {
        await using var before = await StartHostAsync();
        var held = before.Trainer.Hold(message => message is { Stage: 2, Number: 50 });
        var id = await before.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
        var waiting = await before.StartTrainingAsync(OneGame);
        await held.Reached;
        await before.StopWorkerAsync();
        Assert.IsTrue(before.Trainer.Sessions.Single().IsDisposed);
        Assert.AreEqual(TrainingState.Running, before.Store.FindTraining(id)!.State);

        await using var host = new SeriesTestHost(before: before);
        host.StartWorker();
        await host.Store.UntilTrainingStateAsync(waiting, TrainingState.Completed);

        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual((TrainingState.Failed, true), (progress.State, progress.HasUsableModel));
        Assert.AreEqual(
            (TrainingFailureReason.Interrupted, 2, null), (progress.Failure!.Reason, progress.Failure.Stage, progress.Failure.TraceId));
        Assert.HasCount(1, host.Trainer.Sessions);
    }

    /// <summary>The last save was done, so its result stays. An earlier one leaves an interrupted training.</summary>
    [TestMethod]
    [DataRow(true, TrainingState.Completed)]
    [DataRow(false, TrainingState.Failed)]
    public async Task SaveThatIsReportedAsLostCounts(bool last, TrainingState expected)
    {
        await using var host = await StartHostAsync();
        var save = host.Store.HoldSave(item => item.Model is not null && item.Has(TrainingState.Completed) == last);
        var id = await host.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
        await save.Reached;
        save.SaveThenFail(new DatabaseLostException("planned"));
        await host.Log.UntilAsync(LogLevel.Warning, "database is back");

        var training = host.Store.FindTraining(id)!;
        Assert.AreEqual(expected, training.State);
        Assert.AreEqual(last ? null : TrainingFailureReason.Interrupted, training.Failure?.Reason);
        Assert.AreEqual(last ? 2 : 1, host.Store.FindModel(id)!.Stage);
        Assert.IsTrue(host.Trainer.Sessions.Single().IsDisposed);
    }

    [TestMethod]
    public async Task DeletionThatIsReportedAsLostHasHappened()
    {
        await using var host = await StartHostAsync();
        var held = host.Trainer.Hold(message => message.Number == 50);
        var id = await host.StartTrainingAsync(OneGame);
        await held.Reached;
        var save = host.Store.HoldSave(item => item.RemovedTrainings.Count > 0);
        var cancel = host.CancelTrainingAsync(id);
        await save.Reached;
        save.SaveThenFail(new DatabaseLostException("planned"));

        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => cancel);
        await host.Log.UntilAsync(LogLevel.Warning, "database is back");
        Assert.IsNull(host.Store.FindTraining(id));
    }

    /// <summary>The run and the command save the same training; none of them may look like a lost database.</summary>
    [TestMethod]
    public async Task RenameDuringASaveOfTheRunComesAfterIt()
    {
        await using var host = await StartHostAsync();
        var save = host.Store.HoldSave(item => item.Model is not null);
        var id = await host.StartTrainingAsync(Create(maxTurns: 100, stages: 2));
        await save.Reached;
        var rename = host.RenameTrainingAsync(id, "Another");
        Assert.IsFalse(rename.IsCompleted);
        save.Release();
        await rename;

        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        Assert.AreEqual("Another", (await host.GetTrainingAsync(id)).Name);
        Assert.IsEmpty(host.Log.Find(LogLevel.Warning, "is lost"));
    }

    internal static StartTrainingCommand Create(int maxTurns, int stages) => new(
        new TrainingSettings { BlockSharePercent = 0, ActorSpeed = 1, VisionRadius = 10 },
        Seed: 5,
        [.. Enumerable.Range(1, stages).Select(number => new TrainingStageSettings(10 * number, 10 * number, 100, maxTurns))]);

    internal static async Task<SeriesTestHost> StartHostAsync()
    {
        var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        return host;
    }
}
