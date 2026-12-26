using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0015, AC-7 and AC-10: stages with a size that is there twice, their results, their ends and their lines in the log.</summary>
[TestClass]
public sealed class TrainingStagesTests
{
    /// <summary>The actor finds every exit in the stages with a '+' and none in the others, all on maps of 10x10.</summary>
    [TestMethod]
    [DataRow("-+--", "NotReached Reached NotReached NotReached", true)]
    [DataRow("--++", "NotReached NotReached Waiting Waiting", true)]
    [DataRow("+--+", "Reached NotReached NotReached Waiting", true)]
    [DataRow("-+-+", "NotReached Reached NotReached Reached", false)]
    public async Task EveryStageHasItsOwnResultAndTwoBelowTheThresholdEndTheTraining(string plays, string states, bool isReason)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Choose = turn => plays[turn.Stage - 1] == '+' ? TestTrainer.GoToExit(turn) : ActorAction.Stay;
        var id = await host.StartTrainingAsync(Create([.. plays.Select(_ => new TrainingStageSettings(10, 10, 100, 100))]));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var training = await host.GetTrainingAsync(id);
        Assert.AreEqual(states, string.Join(' ', training.Stages.Select(stage => stage.State)));
        Assert.AreEqual(isReason, training.ThresholdNotReached);
        foreach (var (play, stage) in plays.Zip(training.Stages))
        {
            var expected = stage.State == TrainingStageState.Waiting ? (double?)null : play == '+' ? 1 : 0;
            Assert.AreEqual(expected, stage.FoundExitRate, $"Stage {stage.Number}");
            Assert.AreEqual(expected is not null, stage.Episodes >= 100);
        }

        Assert.HasCount(training.Stages.Count(stage => stage.Episodes > 0), host.Trainer.Sessions.Single().Stages);
    }

    [TestMethod]
    public async Task LinesAboutTheEndsOfStagesHaveNumberAndSize()
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.Choose = _ => ActorAction.Stay;

        var id = await host.StartTrainingAsync(TwiceTheSameSize());
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        await host.Trainer.UntilClosedAsync();

        Assert.HasCount(1, host.Log.Find(LogLevel.Information, $"Stage 1 (20x20) of training {id} ended: NotReached, "));
        Assert.HasCount(1, host.Log.Find(LogLevel.Information, $"Stage 2 (20x20) of training {id} ended: NotReached, "));
        Assert.HasCount(2, host.Log.Find(LogLevel.Information, $" of training {id} ended: "));
    }

    [TestMethod]
    [DataRow("text")]
    [DataRow("broken")]
    [DataRow("engine")]
    public async Task LineAboutAnErrorHasNumberAndSizeOfItsStage(string fault)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.OnMessage = message => message is { Stage: 2, Number: 50 } && fault != "engine"
            ? throw new TrainerFailedException("planned", fault == "text" ? "text of the trainer" : null)
            : Task.CompletedTask;
        host.Trainer.Choose = turn => fault == "engine" && turn.Stage == 2 ? (ActorAction)99 : ActorAction.Stay;

        var id = await host.StartTrainingAsync(TwiceTheSameSize());
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);
        await host.Log.UntilAsync(LogLevel.Error, "failed");

        var reason = fault == "engine" ? "EngineFailed" : "TrainerFailed";
        var line = host.Log.Entries.Single(entry => entry.Level == LogLevel.Error).Message;
        Assert.StartsWith($"Training {id} failed: {reason}, stage 2 (20x20), ", line);
        Assert.AreEqual(fault == "text", line.EndsWith("The trainer reported: text of the trainer", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task LineAboutAnInterruptedTrainingHasNumberAndSizeOfItsStage()
    {
        await using var before = await TrainingRunTests.StartHostAsync();
        before.Trainer.Choose = _ => ActorAction.Stay;
        var held = before.Trainer.Hold(message => message is { Stage: 2, Number: 50 });
        var id = await before.StartTrainingAsync(TwiceTheSameSize());
        await held.Reached;
        await before.StopWorkerAsync();

        await using var host = new SeriesTestHost(before: before);
        host.StartWorker();
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);

        await host.Watch.UntilAsync(() => FindLines().Count > 0, "a line about the interrupted training");
        Assert.Contains($"Training {id} failed: Interrupted, stage 2 (20x20), ", FindLines().Single().Message);

        IReadOnlyList<CollectingLog.LogEntry> FindLines() =>
            [.. host.Log.Entries.Where(entry => entry.Message.Contains("Interrupted", StringComparison.Ordinal))];
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("text of the trainer")]
    public async Task LineAboutAnErrorBeforeTheFirstStageNamesNone(string? text)
    {
        await using var host = await TrainingRunTests.StartHostAsync();
        host.Trainer.OnOpen = () => new TrainerFailedException("planned", text);

        var id = await host.StartTrainingAsync(TwiceTheSameSize());
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);
        await host.Log.UntilAsync(LogLevel.Error, "failed");

        Assert.IsNull((await host.GetTrainingAsync(id)).Failure!.Stage);
        var line = host.Log.Entries.Single(entry => entry.Level == LogLevel.Error).Message;
        Assert.StartsWith($"Training {id} failed: TrainerFailed, before the first stage", line);
        Assert.DoesNotContain("20x20", line);
        Assert.AreEqual(text is not null, line.Contains("text of the trainer", StringComparison.Ordinal));
    }

    private static StartTrainingCommand TwiceTheSameSize() =>
        Create([new TrainingStageSettings(20, 20, 100, 100), new TrainingStageSettings(20, 20, 100, 100)]);

    private static StartTrainingCommand Create(TrainingStageSettings[] stages) => new(
        new TrainingSettings { BlockSharePercent = 0, ActorSpeed = 1, VisionRadius = 10 }, Seed: 5, stages);
}
