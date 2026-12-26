using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The points of a run: what gets into them from the games and the trainer, and when they are saved.</summary>
[TestClass]
public sealed class TrainingPointsTests
{
    /// <summary>One game of 8,193 steps in a rollout: three episodes that only stay, each of 2,731 steps.</summary>
    private static readonly StartTrainingCommand OneGame = TrainingRunTests.Create(maxTurns: 2731, stages: 1);

    /// <summary>
    /// Two enemies and the hero only stay, so an episode has 200 decisions of the enemies, one in each message. In each of the 8
    /// games one more is always pending, except at the end of an episode. So 8,192 are completed after 1,025 messages: 5 whole
    /// episodes of every game (1,000 messages, 8,000 decisions) and 24 decisions of the sixth, which counts whole in the second
    /// point. That is made after 2,049 messages (10 episodes and 48 decisions). After 2,600 every game has 13 episodes.
    /// </summary>
    [TestMethod]
    public async Task EpisodeOverACutCountsWholeInTheLaterPoint()
    {
        await using var host = await StartHostAsync();
        host.Trainer.OnMessage = message =>
        {
            host.Clock.Advance(TimeSpan.FromMilliseconds(message.Number == 0 ? 0 : 1));
            return Task.CompletedTask;
        };
        host.Trainer.GetFigures = (_, learning, decisions) => learning switch
        {
            1 => new(decisions, 1, -3),
            2 => new(decisions, 0, null),
            _ => new(decisions, null, 0),
        };
        var id = await host.StartTrainingAsync(Create(LearningMode.Enemies, stages: 1));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var points = await host.GetPointsAsync(id);
        Assert.AreSequenceEqual(
            [(1, 1, 1025L, 40L, 4000L), (2, 1, 2049L, 80L, 8000L), (3, 1, 2600L, 104L, 10_400L)],
            points.Select(point => (point.Number, point.Stage, point.RunningMilliseconds, point.TotalEpisodes, point.TotalSteps)));
        Assert.AreSequenceEqual(
            [(40L, 0L, 0L, 40L, 4000L), (40L, 0L, 0L, 40L, 4000L), (24L, 0L, 0L, 24L, 2400L)],
            points.Select(point => (point.Episodes, point.Exits, point.Catches, point.TurnLimits, point.Steps)));

        // The whole penalty for each enemy, and their average for the episode.
        var sides = points.Select(point => point.Sides.Single()).ToList();
        Assert.IsTrue(sides.TrueForAll(side => side.Side == ActorSide.Enemy));
        Assert.AreSequenceEqual([40L, 40L, 24L], sides.Select(side => side.RewardEpisodes));
        Assert.AreSequenceEqual([-40.0, -40.0, -24.0], sides.Select(side => Math.Round(side.RewardSum, 4)));
        Assert.AreSequenceEqual(
            [(1.0, -3.0), (0.0, null), (null, 0.0)], sides.Select(side => (side.Randomness, side.Prediction)));

        // Each with the save right after its learning, the last one with the result.
        Assert.AreSequenceEqual(
            [(1, 40L), (2, 80L), (3, 104L)],
            host.Store.Saves.Where(save => save.Points.Count > 0)
                .Select(save => (save.Points.Single().Number, save.Trainings.Single().Stages[0].Episodes)));
        Assert.IsTrue(host.Store.Saves.Single(save => save.Models.Count > 0).Has(TrainingState.Completed));
        Assert.HasCount(1, host.Store.Saves.Single(save => save.Models.Count > 0).Points);

        Assert.AreEqual(3, (await host.ListTrainingsAsync()).Items.Single().Points);
        Assert.AreSequenceEqual([3], (await host.GetPointsAsync(id, after: 2)).Select(point => point.Number));
        Assert.IsEmpty(await host.GetPointsAsync(id, after: 3));
        await Assert.ThrowsExactlyAsync<TrainingNotFoundException>(() => host.GetPointsAsync(id + 1));
    }

    /// <summary>The rewards are added up a second time from the messages; whole episodes only.</summary>
    [TestMethod]
    [DataRow(LearningMode.BothInTurns)]
    [DataRow(LearningMode.BothAtOnce)]
    public async Task PointsOfBothSidesAddUpToTheStages(LearningMode mode)
    {
        await using var host = await StartHostAsync();
        host.Trainer.KeepsMessages = true;
        host.Trainer.Choose = turn => (ActorAction)(1 + ((turn.Episode + (int)turn.Input.Span[5]) % 9));
        host.Trainer.GetFigures = (side, _, decisions) => new(decisions, side == ActorSide.Hero ? 0.25 : 0.75, null);
        var id = await host.StartTrainingAsync(Create(mode, stages: 2));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var points = host.Store.GetPoints(id);
        Assert.AreSequenceEqual(Enumerable.Range(1, points.Count), points.Select(point => point.Number));
        var stages = host.Store.FindTraining(id)!.Stages;
        foreach (var stage in stages)
        {
            var own = points.Where(point => point.Stage == stage.Number).ToList();
            Assert.AreEqual(stage.Episodes, own.Sum(point => point.Episodes));
            Assert.IsTrue(own.TrueForAll(point => point.Exits + point.Catches + point.TurnLimits == point.Episodes));
            var (hero, enemies) = AddUp(host.Trainer.Sessions.Single().Messages.Where(message => message.Stage == stage.Number));
            Assert.AreEqual(hero, own.Sum(point => point.Hero!.RewardSum), 0.001);
            Assert.AreEqual(enemies / 2, own.Sum(point => point.Enemies!.RewardSum), 0.001);
            Assert.AreEqual((stage.Episodes, stage.Episodes), (
                own.Sum(point => point.Hero!.RewardEpisodes), own.Sum(point => point.Enemies!.RewardEpisodes)));
        }

        Assert.AreEqual(stages.Sum(stage => stage.Episodes), points[^1].TotalEpisodes);
        Assert.IsTrue(points.All(
            point => point.Hero!.Randomness is null or 0.25 && point.Enemies!.Randomness is null or 0.75));
        Assert.IsTrue(points.Any(point => point.Hero!.Randomness is not null));
        Assert.IsTrue(points.Any(point => point.Enemies!.Randomness is not null));

        static (double Hero, double Enemies) AddUp(IEnumerable<TestTrainer.Message> messages)
        {
            var sides = new Dictionary<(int, ActorId), ActorSide>();
            var open = new Dictionary<int, double[]>();
            var ended = new double[2];
            foreach (var message in messages)
            {
                foreach (var decision in message.Completed)
                {
                    if (!open.TryGetValue(decision.Game, out var sums))
                    {
                        open.Add(decision.Game, sums = new double[2]);
                    }

                    sums[sides[(decision.Game, decision.ActorId)] == ActorSide.Hero ? 0 : 1] += decision.Reward;
                }

                foreach (var game in message.Completed.Where(decision => decision.Ended).Select(decision => decision.Game).Distinct())
                {
                    ended[0] += open[game][0];
                    ended[1] += open[game][1];
                    open.Remove(game);
                }

                foreach (var actor in message.Deciders)
                {
                    sides[(actor.Game, actor.ActorId)] = actor.Side;
                }
            }

            return (ended[0], ended[1]);
        }
    }

    /// <summary>
    /// The clock goes on by 7 ms before every answer, and by an hour while the trainer is off, which is no running time. Every
    /// stage has 2,600 messages after its first one and points after 1,025, 2,049 and 2,600, see above. The saves between them, at
    /// least every 5 s, change nothing in the time.
    /// </summary>
    [TestMethod]
    public async Task RunningTimeGoesOnOverTheStagesWithoutTheWaiting()
    {
        await using var host = await StartHostAsync();
        host.Trainer.OnMessage = _ =>
        {
            host.Clock.Advance(TimeSpan.FromMilliseconds(7));
            return Task.CompletedTask;
        };
        host.Trainer.OnOpen = () =>
        {
            host.Clock.Advance(TimeSpan.FromHours(1));
            return null;
        };
        var id = await host.StartTrainingAsync(Create(LearningMode.Enemies, stages: 2));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        // Every stage has one message more, that of its start.
        long[] messages = [1026, 2050, 2601, 2601 + 1026, 2601 + 2050, 2 * 2601];
        var points = await host.GetPointsAsync(id);
        Assert.AreSequenceEqual(messages.Select(count => 7 * count), points.Select(point => point.RunningMilliseconds));
        Assert.AreSequenceEqual([1, 1, 1, 2, 2, 2], points.Select(point => point.Stage));
        Assert.AreSequenceEqual([40L, 80L, 104L, 144L, 184L, 208L], points.Select(point => point.TotalEpisodes));
        Assert.AreEqual(
            TimeSpan.FromMilliseconds(7 * messages[^1]),
            TimeSpan.FromTicks(host.Store.FindTraining(id)!.Stages.Sum(stage => stage.RunningTime.Ticks)));
        Assert.IsTrue(host.Store.Saves.Any(save => save.Points.Count == 0 && save.Has(TrainingState.Running)
            && save.Trainings.Single().Stages[0].Episodes > 0));
    }

    /// <summary>
    /// The hero is at the exit, or has run into an enemy, before an enemy has had a turn. Nobody learns, so there is one point for
    /// the stage.
    /// </summary>
    [TestMethod]
    public async Task EnemiesThatNeverActHaveEarnedNothingAndAreCounted()
    {
        await using var host = await StartHostAsync(new StraightToExit());
        var command = Create(LearningMode.Enemies, stages: 1);
        var id = await host.StartTrainingAsync(command with
        {
            Settings = command.Settings with { ActorSpeed = 10, VisionRadius = 100, ActorBrain = BrainKind.GoRight },
        });
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var point = host.Store.GetPoints(id).Single();
        Assert.AreEqual((1, 104L, 104L), (point.Number, point.Episodes, point.Exits + point.Catches));
        Assert.AreEqual(new PointOfSide(0, 104, null, null), point.Enemies);
        Assert.IsNull(point.Hero);
    }

    /// <summary>
    /// Without enemies the progress is saved before a learning, so the point after it waits. The failure saves it; the episode
    /// that has ended since then is dropped.
    /// </summary>
    [TestMethod]
    public async Task FailureSavesThePointThatWaits()
    {
        await using var host = await StartHostAsync();
        host.Trainer.OnMessage = message => message.Number == 8193 + 2800
            ? throw new TrainerFailedException("planned") : Task.CompletedTask;
        var id = await host.StartTrainingAsync(OneGame);
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Failed);

        var point = host.Store.GetPoints(id).Single();
        Assert.AreEqual((1, 3L, 3L), (point.Number, point.Episodes, point.TotalEpisodes));
        Assert.IsTrue(host.Store.Saves.Single(save => save.Points.Count > 0).Has(TrainingState.Failed));
    }

    /// <summary>
    /// 5 rollouts of 7 games with 3 whole episodes each, so 105 episodes. The point of a learning is in the save before the next
    /// one, that of the last learning in the save of the end.
    /// </summary>
    [TestMethod]
    public async Task EveryPointIsSavedOnceWithTheNextSave()
    {
        await using var host = await StartHostAsync();
        var id = await host.StartTrainingAsync(TrainingRunTests.Create(maxTurns: 683, stages: 1));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var points = host.Store.GetPoints(id);
        Assert.AreSequenceEqual([(1, 21L), (2, 21L), (3, 21L), (4, 21L), (5, 21L)], points.Select(point => (point.Number, point.Episodes)));
        Assert.AreSequenceEqual(
            [(1, 42L), (1, 63L), (1, 84L), (1, 105L), (1, 105L)],
            host.Store.Saves.Where(save => save.Points.Count > 0)
                .Select(save => (save.Points.Count, save.Trainings.Single().Stages[0].Episodes)));
    }

    /// <summary>The save was done, but its answer was lost. The training is interrupted, and no point is there twice.</summary>
    [TestMethod]
    public async Task SaveThatIsReportedAsLostHasItsPointsOnce()
    {
        await using var host = await StartHostAsync();
        var save = host.Store.HoldSave(item => item.Points.Any(point => point.Number == 2));
        var id = await host.StartTrainingAsync(Create(LearningMode.Enemies, stages: 1));
        await save.Reached;
        save.SaveThenFail(new DatabaseLostException("planned"));
        await host.Log.UntilAsync(LogLevel.Warning, "database is back");

        Assert.AreEqual(TrainingFailureReason.Interrupted, host.Store.FindTraining(id)!.Failure!.Reason);
        Assert.AreSequenceEqual([1, 2], host.Store.GetPoints(id).Select(point => point.Number));
    }

    [TestMethod]
    public async Task CancelDuringASaveLeavesNoPoint()
    {
        await using var host = await StartHostAsync();
        var save = host.Store.HoldSave(item => item.Points.Any(point => point.Number == 2));
        var id = await host.StartTrainingAsync(Create(LearningMode.Enemies, stages: 1));
        await save.Reached;
        var cancel = host.CancelTrainingAsync(id);
        save.Release();
        await cancel;

        Assert.IsEmpty(host.Store.GetPoints(id));
        await Assert.ThrowsExactlyAsync<TrainingNotFoundException>(() => host.GetPointsAsync(id));
    }

    /// <summary>Two enemies, stages of 100 episodes with 100 turns.</summary>
    private static StartTrainingCommand Create(LearningMode mode, int stages) => new(
        TrainingSettings.GetDefaults(mode, 2) with
        {
            BlockSharePercent = 0, LearningsPerPhase = mode == LearningMode.BothInTurns ? 1 : null,
        },
        Seed: 5,
        [.. Enumerable.Repeat(new TrainingStageSettings(10, 10, 100, 100, WithEnemies: true), stages)]);

    /// <summary>Everybody stays unless the test says something else.</summary>
    private static async Task<SeriesTestHost> StartHostAsync(IDecisionService? brains = null)
    {
        var host = new SeriesTestHost(decisions: brains ?? new Staying());
        host.Trainer.Choose = _ => ActorAction.Stay;
        await host.StartReadyWorkerAsync();
        return host;
    }

    private sealed class Staying : IDecisionService, IEpisodeDecisions
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

        public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                [new ActorDecision(observations.Single().ActorId, ActorAction.Stay)]);
    }

    /// <summary>For a hero that sees the whole map and has enough steps for it.</summary>
    private sealed class StraightToExit : IDecisionService, IEpisodeDecisions
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

        public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
        {
            var observation = observations.Single();
            var exit = observation.VisibleCells
                .Single(cell => cell.Objects.Any(item => item.Kind == GridObjectKind.Exit)).Position;
            return ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
            [
                new ActorDecision(observation.ActorId, TestModelInputs.GetWayToExit(
                    [0, 0, 0, exit.X - observation.Position.X, exit.Y - observation.Position.Y, 0])),
            ]);
        }
    }
}
