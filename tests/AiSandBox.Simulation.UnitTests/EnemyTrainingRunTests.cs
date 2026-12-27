using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Runs of trainings with enemies, with a trainer that learns nothing (spec 0014, requirements 15 to
/// 22). <see cref="TestTrainer"/> checks the rules of every message.
/// </summary>
[TestClass]
public sealed class EnemyTrainingRunTests
{
    private const long Seed = 5;

    /// <summary>Two enemies with 2 steps in each of 2 turns.</summary>
    private static readonly StartTrainingCommand EnemiesLearn = CreateForEnemies(count: 2, maxTurns: 2, stages: 1);

    [TestMethod]
    public async Task OnlyTheEnemiesAreAskedAndTheHeroIsPlayedByItsBrain()
    {
        var brains = new Opponent(_ => ActorAction.Stay);
        await using var host = await StartHostAsync(brains);
        host.Trainer.KeepsMessages = true;
        host.Trainer.Choose = _ => ActorAction.Stay;

        var id = await host.StartTrainingAsync(EnemiesLearn);
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var session = host.Trainer.Sessions.Single();
        Assert.AreEqual(ModelInputVersion.WithEnemies, session.Request.InputVersion);
        Assert.AreSequenceEqual([new LearningSide(ActorSide.Enemy, TestModelInputs.Size)], session.Request.Sides);
        Assert.AreEqual(new TrainerStage(8, 8192, 256), session.Stages.Single());
        Assert.IsTrue(brains.Setups.All(setup => setup.Actors.Single() is { Side: ActorSide.Hero, Brain: BrainKind.GoRight }));

        // A whole turn each: 4 decisions in an episode, each with half of the penalty, which every enemy gets once.
        var completed = session.Messages.SelectMany(message => message.Completed).ToList();
        Assert.IsTrue(completed.TrueForAll(decision => decision.Reward == -0.5f));
        Assert.HasCount(104 * 4, completed);
        Assert.HasCount(104 * 2, completed.Where(decision => decision.Ended));

        var progress = await host.GetTrainingAsync(id);
        var stage = progress.Stages.Single();
        Assert.AreEqual((104L, 8, null), (stage.Episodes, stage.Games, stage.StepsPerGame));
        Assert.AreEqual((0.0, 0.0, 1.0), (stage.FoundExitRate, stage.CaughtRate, stage.TurnLimitRate));
        Assert.AreEqual(new LearningSideProgress(ActorSide.Enemy, 1, true), progress.Sides.Single());
        Assert.IsNull(host.Store.FindModel(id));
        Assert.AreEqual(ModelInputVersion.WithEnemies, host.Store.FindModel(id, ActorSide.Enemy)!.InputVersion);
        Assert.AreEqual(
            new ModelSummary(id, progress.Name, ActorSide.Enemy, 5, SeesEnemies: true, TrainingFailed: false),
            (await host.ListModelsAsync()).Single());
    }

    /// <summary>
    /// What is left of the rewards without the price of the steps: nothing before the end, and there the same for every enemy,
    /// except for the one that has caught.
    /// </summary>
    [TestMethod]
    public async Task EveryEnemyGetsTheCatchAndOneTheBonus()
    {
        const int maxTurns = 40;
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.KeepsMessages = true;
        host.Trainer.Choose = Wander;
        var id = await host.StartTrainingAsync(CreateForEnemies(count: 3, maxTurns, stages: 1));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var open = new Dictionary<(int Game, ActorId Actor), ActorAction>();
        var ends = new List<double[]>();
        var left = new Dictionary<(int Game, ActorId Actor), float>();
        foreach (var message in host.Trainer.Sessions.Single().Messages)
        {
            foreach (var game in message.Completed.GroupBy(decision => decision.Game))
            {
                var rewards = game.Select(decision =>
                {
                    var key = (decision.Game, decision.ActorId);
                    var used = open[key] == ActorAction.Stay ? left[key] : 1;
                    return (decision.Ended, Left: Math.Round(decision.Reward + (used / (2.0 * maxTurns)), 4));
                }).ToList();
                Assert.IsTrue(rewards.TrueForAll(reward => reward.Ended || reward.Left == 0));
                if (rewards[0].Ended)
                {
                    ends.Add([.. rewards.Select(reward => reward.Left).Order()]);
                }
            }

            foreach (var actor in message.Deciders)
            {
                open[(actor.Game, actor.ActorId)] = Wander(new TestTrainer.Turn(1, actor.Game, 1, actor));
                left[(actor.Game, actor.ActorId)] = actor.Input.Span[2];
            }
        }

        // With an enemy that has not decided yet there are fewer. Its catch cannot happen, because the hero only stays.
        var caught = ends.Where(end => end[^1] > 0).ToList();
        Assert.IsNotEmpty(caught);
        Assert.IsTrue(caught.TrueForAll(end => end[^1] == 1.2 && end.SkipLast(1).All(reward => reward == 1)));
        Assert.IsTrue(ends.Except(caught).All(end => end.All(reward => reward == 0)));
        var stage = host.Store.FindTraining(id)!.Stages.Single();
        Assert.AreEqual((stage.Episodes, stage.LatestCaught), (ends.Count, caught.Count));

        static ActorAction Wander(TestTrainer.Turn turn)
        {
            var input = turn.Input.Span;
            return (ActorAction)(1 + (((int)input[0] * 7) + ((int)input[1] * 3) + (int)input[5]) % 9);
        }
    }

    /// <summary>The hero is at the exit in its first turn, so nobody ever needs an action.</summary>
    [TestMethod]
    public async Task EnemiesThatNeverActLeaveNoModelAndTheQueueGoesOn()
    {
        await using var host = await StartHostAsync(new Opponent(GoToExit));
        host.Trainer.KeepsMessages = true;
        var command = CreateForEnemies(count: 1, maxTurns: 5, stages: 3);
        var id = await host.StartTrainingAsync(command with
        {
            Settings = command.Settings with { ActorSpeed = 10, VisionRadius = 100, ActorBrain = BrainKind.GoRight },
        });
        var next = await host.StartTrainingAsync(EnemiesLearn);
        await host.Store.UntilTrainingStateAsync(next, TrainingState.Completed);

        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual((TrainingState.Completed, true), (progress.State, progress.ThresholdNotReached));
        Assert.AreSequenceEqual([104L, 104L, 0L], progress.Stages.Select(stage => stage.Episodes));
        Assert.AreEqual(new LearningSideProgress(ActorSide.Enemy, 0, false), progress.Sides.Single());
        Assert.IsNull(host.Store.FindModel(id, ActorSide.Enemy));
        Assert.AreEqual(next, (await host.ListModelsAsync()).Single().Id);
        var messages = host.Trainer.Sessions[0].Messages;
        Assert.HasCount(2 * 13, messages);
        Assert.IsTrue(messages.All(message => message.Completed.Length + message.Deciders.Length == 0));
    }

    [TestMethod]
    public async Task HeroLearnsInStagesWithAndWithoutEnemies()
    {
        var messages = new List<string>();
        for (var run = 0; run < 2; run++)
        {
            var brains = new Opponent(_ => ActorAction.Stay);
            await using var host = await StartHostAsync(brains);
            host.Trainer.KeepsMessages = true;
            var id = await host.StartTrainingAsync(CreateForHero());
            await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

            var session = host.Trainer.Sessions.Single();
            Assert.AreEqual(ModelInputVersion.WithEnemies, session.Request.InputVersion);
            Assert.AreSequenceEqual([new TrainerStage(8, 8192, 256), new TrainerStage(8, 8192, 256)], session.Stages);
            Assert.IsTrue(session.Messages.All(message => message.Deciders.All(actor => actor.Side == ActorSide.Hero)));

            // Without enemies there is nobody to play for Host. The first episodes of the second stage have them all.
            Assert.IsTrue(brains.Setups.All(
                setup => setup.Actors.Count == 2 && setup.Actors.All(actor => actor.Side == ActorSide.Enemy)));
            var stages = host.Store.FindTraining(id)!.Stages;
            Assert.IsInRange((int)stages[1].Episodes, (int)stages[1].Episodes + 8, brains.Setups.Count);
            messages.Add(string.Join('\n', session.Messages.Select(message =>
                $"{string.Join(' ', message.Completed)} {string.Join(' ', message.Deciders.Select(
                    actor => $"{actor.Game} {actor.ActorId} {string.Join(',', actor.Input.ToArray())}"))}")));
        }

        Assert.AreEqual(messages[0], messages[1]);
    }

    /// <summary>AC-16: the hero always wins, so its success is above the threshold from the first episodes on.</summary>
    [TestMethod]
    public async Task ThresholdThatIsReachedEarlyDoesNotEndTheStage()
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.Choose = TestTrainer.GoToExit;
        var command = CreateForHero();
        var marked = command.Stages![1] with { Episodes = 300 };

        var id = await host.StartTrainingAsync(command with { Stages = [marked, marked] });
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        foreach (var stage in (await host.GetTrainingAsync(id)).Stages)
        {
            Assert.AreEqual(TrainingStageState.Reached, stage.State);
            Assert.IsGreaterThan(0.6, stage.FoundExitRate!.Value);
            Assert.IsInRange(300, 307, (int)stage.Episodes);
        }
    }

    /// <summary>
    /// A stage has 104 episodes x 100 turns: 10,400 decisions of the hero and 20,800 of the enemies. With one learning per phase
    /// the hero learns from its first 8,192, then the enemies from what is left of theirs at the end; the next stage goes on with
    /// the hero. At the same time the hero learns once from 8,192 and once from its rest in every stage, the enemies twice and once.
    /// </summary>
    [TestMethod]
    [DataRow(1, 2, 2)]
    [DataRow(null, 4, 6)]
    public async Task BothSidesAreAskedAllTheTimeAndTheirModelsAreSavedTogether(
        int? learningsPerPhase, int learningsOfHero, int learningsOfEnemies)
    {
        var brains = new Opponent(_ => ActorAction.Stay);
        await using var host = await StartHostAsync(brains);
        host.Trainer.KeepsMessages = true;
        host.Trainer.Choose = _ => ActorAction.Stay;
        host.Trainer.GetModelOfSide = (stage, side) => [(byte)stage, (byte)side];

        var id = await host.StartTrainingAsync(CreateForBoth(learningsPerPhase));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var session = host.Trainer.Sessions.Single();
        Assert.AreEqual(
            (learningsPerPhase ?? 0, ModelInputVersion.WithEnemies),
            (session.Request.LearningsPerPhase, session.Request.InputVersion));
        Assert.AreSequenceEqual(
            [new LearningSide(ActorSide.Hero, TestModelInputs.Size), new LearningSide(ActorSide.Enemy, TestModelInputs.Size)],
            session.Request.Sides);
        Assert.IsEmpty(brains.Setups, "Host plays nobody.");

        // The sides of game 0 in the order of the turn, also after a change of the side that learns.
        var asked = session.Messages.Where(message => message.Stage == 1 && !message.FinishesStage)
            .Select(message => message.Deciders.Single(actor => actor.Game == 0).Side).ToList();
        Assert.IsTrue(asked.Index().All(item => item.Item == (item.Index % 3 == 0 ? ActorSide.Hero : ActorSide.Enemy)));

        var progress = await host.GetTrainingAsync(id);
        Assert.AreSequenceEqual(
            [
                new LearningSideProgress(ActorSide.Hero, learningsOfHero, true),
                new LearningSideProgress(ActorSide.Enemy, learningsOfEnemies, true),
            ],
            progress.Sides);
        Assert.IsTrue(progress.Stages.All(stage => stage.State == TrainingStageState.Finished));
        Assert.AreSequenceEqual(new byte[] { 2, (byte)ActorSide.Hero }, host.Store.FindModel(id)!.Onnx);
        Assert.AreSequenceEqual(new byte[] { 2, (byte)ActorSide.Enemy }, host.Store.FindModel(id, ActorSide.Enemy)!.Onnx);
        Assert.HasCount(2, await host.ListModelsAsync());
        Assert.IsTrue(host.Store.Saves.SelectMany(save => save.Trainings)
            .All(training => training.HeroModelStage == training.EnemyModelStage));
    }

    /// <summary>AC-17: a pair is never mixed from two stages.</summary>
    [TestMethod]
    [DataRow(1, ActorSide.Hero)]
    [DataRow(1, ActorSide.Enemy)]
    [DataRow(null, ActorSide.Hero)]
    [DataRow(null, ActorSide.Enemy)]
    public async Task DamagedModelOfOneSideKeepsThePairOfTheStageBefore(int? learningsPerPhase, ActorSide damaged)
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.Choose = _ => ActorAction.Stay;
        host.Trainer.GetModelOfSide = (stage, side) =>
            stage == 2 && side == damaged ? TestTrainer.BadModel : [(byte)stage, (byte)side];

        var id = await host.StartTrainingAsync(CreateForBoth(learningsPerPhase));
        var next = await host.StartTrainingAsync(EnemiesLearn);
        await host.Store.UntilTrainingStateAsync(next, TrainingState.Completed);

        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual(
            (TrainingState.Failed, TrainingFailureReason.TrainerFailed, 2),
            (progress.State, progress.Failure!.Reason, progress.Failure.Stage));
        Assert.IsTrue(progress.Sides.All(side => side.HasUsableModel));
        Assert.AreSequenceEqual(new byte[] { 1, (byte)ActorSide.Hero }, host.Store.FindModel(id)!.Onnx);
        Assert.AreSequenceEqual(new byte[] { 1, (byte)ActorSide.Enemy }, host.Store.FindModel(id, ActorSide.Enemy)!.Onnx);
        Assert.AreEqual(0, host.Models.Loaded);
    }

    /// <summary>The enemies only wait. Their model is not saved, but it has to be right all the same.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SideThatHasNeverLearnedHasNoModel(bool isDamaged)
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.Choose = _ => ActorAction.Stay;
        host.Trainer.GetModelOfSide = (stage, side) =>
            isDamaged && side == ActorSide.Enemy ? TestTrainer.BadModel : [(byte)stage];

        var id = await host.StartTrainingAsync(CreateForBoth(learningsPerPhase: 100));
        await host.Store.UntilTrainingStateAsync(id, isDamaged ? TrainingState.Failed : TrainingState.Completed);

        Assert.IsNull(host.Store.FindModel(id, ActorSide.Enemy));
        Assert.AreEqual(isDamaged, host.Store.FindModel(id) is null);
        if (!isDamaged)
        {
            Assert.AreSequenceEqual(
                [new LearningSideProgress(ActorSide.Hero, 4, true), new LearningSideProgress(ActorSide.Enemy, 0, false)],
                (await host.GetTrainingAsync(id)).Sides);
            Assert.AreEqual(ActorSide.Hero, (await host.ListModelsAsync()).Single().Side);
        }
    }

    /// <summary>The check of a model that is not saved changes nothing for one side as long as the model is right.</summary>
    [TestMethod]
    [DataRow(ActorSide.Hero, false)]
    [DataRow(ActorSide.Hero, true)]
    [DataRow(ActorSide.Enemy, false)]
    [DataRow(ActorSide.Enemy, true)]
    public async Task SideThatLearnsAloneAndHasNotYetHasNoModel(ActorSide side, bool isDamaged)
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.Learns = false;
        if (isDamaged)
        {
            host.Trainer.GetModel = _ => TestTrainer.BadModel;
        }

        var id = await host.StartTrainingAsync(side == ActorSide.Hero ? CreateForHero() : EnemiesLearn);
        await host.Store.UntilTrainingStateAsync(id, isDamaged ? TrainingState.Failed : TrainingState.Completed);

        var progress = await host.GetTrainingAsync(id);
        Assert.AreEqual(
            isDamaged ? (TrainingFailureReason.TrainerFailed, 1) : (null, null),
            ((TrainingFailureReason?)progress.Failure?.Reason, progress.Failure?.Stage));
        Assert.AreEqual(new LearningSideProgress(side, 0, false), progress.Sides.Single());
        Assert.IsNull(host.Store.FindModel(id, side));
        Assert.IsEmpty(await host.ListModelsAsync());
        Assert.AreEqual(0, host.Models.Loaded);
    }

    /// <summary>Not at every message, but as soon as the side has learned, and at the end.</summary>
    [TestMethod]
    public async Task ProgressIsSavedWhenTheSideHasLearned()
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.Choose = _ => ActorAction.Stay;

        // 104 episodes x 2 enemies x 100 turns are 20,800 decisions.
        var id = await host.StartTrainingAsync(CreateForEnemies(count: 2, maxTurns: 100, stages: 1));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        Assert.AreSequenceEqual(
            [0, 1, 2, 3],
            host.Store.Saves.SelectMany(save => save.Trainings)
                .Where(training => training.Stages[0].State != TrainingStageState.Waiting)
                .Select(training => training.EnemyLearnings!.Value));
        Assert.AreEqual(3, host.Store.FindTraining(id)!.EnemyLearnings);
    }

    [TestMethod]
    public async Task ProgressIsSavedAfterFiveSecondsWithoutLearning()
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        host.Trainer.Learns = false;
        host.Trainer.Choose = _ => ActorAction.Stay;
        host.Trainer.OnMessage = message =>
        {
            if (message.Number is 10 or 20)
            {
                host.Clock.Advance(message.Number == 10
                    ? TrainingRun.ProgressInterval : TrainingRun.ProgressInterval - TimeSpan.FromMilliseconds(1));
            }

            return Task.CompletedTask;
        };
        var id = await host.StartTrainingAsync(EnemiesLearn);
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        // After message 10 two episodes of each game are over, at 4 messages for each.
        Assert.AreSequenceEqual(
            [0L, 16L, 104L],
            host.Store.Saves.SelectMany(save => save.Trainings)
                .Where(training => training.Stages[0].State != TrainingStageState.Waiting)
                .Select(training => training.Stages[0].Episodes));
    }

    /// <summary>The chain: the model of the enemies plays against the hero, and is loaded only while that learns.</summary>
    [TestMethod]
    public async Task OpponentPlaysWithTheModelOfAnotherTraining()
    {
        var brains = new Opponent(_ => ActorAction.Stay);
        await using var host = await StartHostAsync(brains);
        var enemies = await TrainEnemiesAsync(host);
        var held = host.Trainer.Hold(message => message is { Stage: 2, Number: 3 });

        var running = await host.StartTrainingAsync(CreateForHero(enemies));
        await held.Reached;
        Assert.AreEqual(1, host.Models.Loaded);
        Assert.IsTrue(brains.Setups[^1].Actors.All(actor => actor is { Brain: BrainKind.TrainedModel, Model: not null }));
        var waiting = await host.StartTrainingAsync(CreateForHero(enemies));

        var refused = await Assert.ThrowsExactlyAsync<ModelInUseException>(() => host.CancelTrainingAsync(enemies));
        Assert.AreSequenceEqual(
            [$"PPO hero 10x10 b0 r10 s3 e2 #{running}", $"PPO hero 10x10 b0 r10 s3 e2 #{waiting}"], refused.TrainingNames);
        await host.CancelTrainingAsync(waiting);
        held.Release();
        await host.Store.UntilTrainingStateAsync(running, TrainingState.Completed);
        await host.Models.UntilDisposedAsync();

        Assert.AreEqual(new UsedModel("Hunters", false), (await host.GetTrainingAsync(running)).OpponentModel);
        await host.CancelTrainingAsync(enemies);
        var progress = await host.GetTrainingAsync(running);
        Assert.AreEqual(new UsedModel("Hunters", true), progress.OpponentModel);
        Assert.AreEqual(enemies, progress.Settings.Enemies.ModelId);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OpponentWithoutItsModelFailsTheTrainingAndTheQueueGoesOn(bool isMissing)
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        var enemies = await TrainEnemiesAsync(host);
        host.Store.SetModelFile(enemies, isMissing ? null : TestTrainer.BadModel, ActorSide.Enemy);

        var id = await host.StartTrainingAsync(CreateForHero(enemies));
        var next = await host.StartTrainingAsync(CreateForHero());
        await host.Store.UntilTrainingStateAsync(next, TrainingState.Completed);

        var failure = (await host.GetTrainingAsync(id)).Failure!;
        Assert.AreEqual((TrainingFailureReason.EngineFailed, null), (failure.Reason, failure.Stage));
        Assert.HasCount(2, host.Trainer.Sessions, "The trainer was not asked for it.");
        Assert.AreEqual(0, host.Models.Loaded);
    }

    [TestMethod]
    public async Task OpponentGetsOnlyAModelOfItsSideWithItsRadius()
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        var enemies = await TrainEnemiesAsync(host);
        var hero = await host.StartTrainingAsync(CreateForHero());
        await host.Store.UntilTrainingStateAsync(hero, TrainingState.Completed);
        var command = CreateForHero(enemies);
        var otherRadius = command with
        {
            Settings = command.Settings with { Enemies = command.Settings.Enemies with { VisionRadius = 9 } },
        };
        var againstHero = EnemiesLearn with
        {
            Settings = EnemiesLearn.Settings with { ActorBrain = BrainKind.TrainedModel, ModelId = enemies },
        };

        await AssertRefusedAsync("Enemies.ModelId", () => host.StartTrainingAsync(CreateForHero(hero)));
        await AssertRefusedAsync("Enemies.ModelId", () => host.StartTrainingAsync(CreateForHero(99)));
        await AssertRefusedAsync("Enemies.VisionRadius", () => host.StartTrainingAsync(otherRadius));
        await AssertRefusedAsync("ModelId", () => host.StartTrainingAsync(againstHero));

        var id = await host.StartTrainingAsync(otherRadius with { UseRadiusOfModel = true });
        Assert.AreEqual(5, host.Store.FindTraining(id)!.Settings.Enemies.VisionRadius);
        id = await host.StartTrainingAsync(againstHero with
        {
            Settings = againstHero.Settings with { ModelId = hero }, UseRadiusOfModel = true,
        });
        Assert.AreEqual(10, host.Store.FindTraining(id)!.Settings.VisionRadius);
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
    }

    /// <summary>Series, live runs and presets check the side of every model and use both.</summary>
    [TestMethod]
    public async Task EpisodesPlayWithTheModelsOfBothSides()
    {
        var brains = new Opponent(_ => ActorAction.Stay);
        await using var host = await StartHostAsync(brains);
        var enemies = await TrainEnemiesAsync(host);
        var hero = await host.StartTrainingAsync(CreateForHero() with { Name = "Runner" });
        await host.Store.UntilTrainingStateAsync(hero, TrainingState.Completed);
        var map = new MapSettings { EnemyCount = 2 };
        var both = new LiveRunSettings
        {
            Map = map,
            MaxTurns = 1,
            ActorBrain = BrainKind.TrainedModel,
            ModelId = hero,
            Enemies = new EnemySettings { Brain = BrainKind.TrainedModel, ModelId = enemies, VisionRadius = 9 },
        };
        var swapped = both with { ModelId = enemies };
        var swappedEnemies = both with { Enemies = both.Enemies with { ModelId = hero } };

        await AssertRefusedAsync("ModelId", () => host.StartLiveRunAsync(swapped, 1, useRadiusOfModel: true));
        await AssertRefusedAsync("Enemies.ModelId", () => host.StartLiveRunAsync(swappedEnemies, 1, useRadiusOfModel: true));
        await AssertRefusedAsync(
            "Enemies.VisionRadius", () => host.StartLiveRunAsync(both with { VisionRadius = 10 }, 1));
        await AssertRefusedAsync("ModelId", () => host.StartAsync(ToSeries(swapped)));
        await AssertRefusedAsync("Enemies.ModelId", () => host.StartAsync(ToSeries(swappedEnemies)));
        await AssertRefusedAsync(
            "Enemies.ModelId", () => host.SavePresetForAnswerAsync("a", ToPreset(swappedEnemies), useRadiusOfModel: true));

        var run = await host.StartLiveRunAsync(both, 1, useRadiusOfModel: true);
        var ended = await host.UntilLiveRunEndedAsync(run);
        Assert.AreEqual(
            (LiveRunState.Completed, new UsedModel("Runner", false), new UsedModel("Hunters", false)),
            (ended.State, ended.Model, ended.EnemyModel));
        Assert.AreEqual((10, 5), (ended.Settings.VisionRadius, ended.Settings.Enemies.VisionRadius));
        var series = await host.StartAsync(ToSeries(both));
        await host.Store.UntilStateAsync(series, SeriesState.Completed);
        Assert.IsTrue(brains.Setups[^1].Actors.All(actor => actor.Model is not null));
        await host.Models.UntilDisposedAsync();
        var preset = await host.SavePresetForAnswerAsync("a", ToPreset(both), useRadiusOfModel: true);
        Assert.AreEqual(("Runner", "Hunters", 5), (preset.ModelName, preset.EnemyModelName, preset.Settings.Enemies.VisionRadius));

        var refused = await Assert.ThrowsExactlyAsync<ModelInUseException>(() => host.CancelTrainingAsync(enemies));
        Assert.AreSequenceEqual(["a"], refused.PresetNames);
        await host.DeletePresetAsync(preset.Id);
        await host.CancelTrainingAsync(enemies);
        var progress = await host.GetAsync(series);
        Assert.AreEqual(
            (new UsedModel("Runner", false), new UsedModel("Hunters", true)), (progress.Model, progress.EnemyModel));
        Assert.AreEqual(new UsedModel("Hunters", true), host.GetLiveRun(run).EnemyModel);
        await Assert.ThrowsExactlyAsync<ModelDeletedException>(() => host.SaveLiveRunAsync(run));
    }

    /// <summary>Without enemies their brain has no effect, so its model is not even looked for.</summary>
    [TestMethod]
    public async Task ModelOfNoEnemiesIsNotUsed()
    {
        await using var host = await StartHostAsync(new Opponent(_ => ActorAction.Stay));
        var settings = new LiveRunSettings
        {
            MaxTurns = 1, Enemies = new EnemySettings { Brain = BrainKind.TrainedModel, ModelId = 99 },
        };

        var run = await host.UntilLiveRunEndedAsync(await host.StartLiveRunAsync(settings, 1));
        var series = await host.StartAsync(ToSeries(settings));
        var preset = await host.SavePresetForAnswerAsync("a", ToPreset(settings));

        Assert.AreEqual((LiveRunState.Completed, new EnemySettings()), (run.State, run.Settings.Enemies));
        await host.Store.UntilStateAsync(series, SeriesState.Completed);
        Assert.AreEqual(new EnemySettings(), (await host.GetAsync(series)).Settings.Enemies);
        Assert.AreEqual(new EnemySettings(), preset.Settings.Enemies);
    }

    private static StartTrainingCommand CreateForEnemies(int count, int maxTurns, int stages) => new(
        TrainingSettings.GetDefaults(LearningMode.Enemies, count) with { BlockSharePercent = 0 },
        Seed,
        [.. Enumerable.Repeat(new TrainingStageSettings(10, 10, 100, maxTurns, WithEnemies: true), stages)]);

    /// <summary>Two stages with two enemies.</summary>
    /// <param name="learningsPerPhase">Null: both sides learn at the same time.</param>
    private static StartTrainingCommand CreateForBoth(int? learningsPerPhase) => new(
        TrainingSettings.GetDefaults(learningsPerPhase is null ? LearningMode.BothAtOnce : LearningMode.BothInTurns, 2) with
        {
            BlockSharePercent = 0, LearningsPerPhase = learningsPerPhase,
        },
        Seed,
        [.. Enumerable.Repeat(new TrainingStageSettings(10, 10, 100, 100, WithEnemies: true), 2)]);

    /// <summary>A stage without enemies and one with two of them.</summary>
    /// <param name="opponent">The model of the enemies. Null: they play with the Chaser.</param>
    private static StartTrainingCommand CreateForHero(long? opponent = null)
    {
        var settings = TrainingSettings.GetDefaults(LearningMode.Hero, 2);
        return new StartTrainingCommand(
            settings with
            {
                BlockSharePercent = 0,
                VisionRadius = 10,
                Enemies = opponent is null
                    ? settings.Enemies
                    : settings.Enemies with { Brain = BrainKind.TrainedModel, ModelId = opponent },
            },
            Seed,
            [new(10, 10, 100, 20), new(10, 10, 100, 20, WithEnemies: true)]);
    }

    private static StartSeriesCommand ToSeries(LiveRunSettings settings) => new(
        new SeriesSettings
        {
            Episodes = 1,
            Map = settings.Map,
            MaxTurns = settings.MaxTurns,
            ActorBrain = settings.ActorBrain,
            ModelId = settings.ModelId,
            Enemies = settings.Enemies,
        },
        1,
        Threads: null,
        UseRadiusOfModel: true,
        UseRadiusOfEnemyModel: true);

    private static PresetSettings ToPreset(LiveRunSettings settings) => new()
    {
        Map = settings.Map, ActorBrain = settings.ActorBrain, ModelId = settings.ModelId, Enemies = settings.Enemies,
    };

    private static async Task<long> TrainEnemiesAsync(SeriesTestHost host)
    {
        var id = await host.StartTrainingAsync(EnemiesLearn with { Name = "Hunters" });
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        await host.Trainer.UntilClosedAsync();
        return id;
    }

    private static async Task AssertRefusedAsync(string setting, Func<Task> start) => Assert.AreEqual(
        setting, (await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(start)).Setting);

    private static async Task<SeriesTestHost> StartHostAsync(IDecisionService brains)
    {
        var host = new SeriesTestHost(decisions: brains);
        await host.StartReadyWorkerAsync();
        return host;
    }

    /// <summary>Up and to the right when it does not see the exit.</summary>
    private static ActorAction GoToExit(Observation observation)
    {
        var exit = observation.VisibleCells
            .Where(cell => cell.Objects.Any(item => item.Kind == GridObjectKind.Exit))
            .Select(cell => cell.Position)
            .SingleOrDefault(observation.Position);
        return TestModelInputs.GetWayToExit(
            [0, 0, 0, exit.X - observation.Position.X, exit.Y - observation.Position.Y, 0]);
    }

    /// <summary>The brains of Host: notes for whom they were asked.</summary>
    private sealed class Opponent(Func<Observation, ActorAction> choose) : IDecisionService
    {
        private readonly Lock gate = new();
        private readonly List<DecisionSetup> setups = [];

        public IReadOnlyList<DecisionSetup> Setups
        {
            get
            {
                lock (gate)
                {
                    return [.. setups];
                }
            }
        }

        public IEpisodeDecisions StartEpisode(DecisionSetup setup)
        {
            lock (gate)
            {
                setups.Add(setup);
            }

            return new Episode(setup.Actors.Select(actor => actor.Id).ToHashSet(), choose);
        }

        private sealed class Episode(HashSet<ActorId> actors, Func<Observation, ActorAction> choose) : IEpisodeDecisions
        {
            public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
                IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
            {
                var observation = observations.Single();
                Assert.Contains(observation.ActorId, actors);
                return ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                    [new ActorDecision(observation.ActorId, choose(observation))]);
            }
        }
    }
}
