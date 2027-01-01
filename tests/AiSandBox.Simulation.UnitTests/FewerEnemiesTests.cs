using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Spec 0023, AC-14: the number of games with fewer enemies than set is that of exactly the ended games. Which games have ended is
/// read from the messages to the trainer, and how many enemies each had from its first state.
/// </summary>
[TestClass]
public sealed class FewerEnemiesTests
{
    private const long Seed = 51;
    private const int Typed = 8;

    [TestMethod]
    [DataRow(LearningMode.Hero, DisplayName = "The enemies do not learn")]
    [DataRow(LearningMode.BothAtOnce)]
    public async Task OnlyTheEndedGamesOfTheStageAreCounted(LearningMode learns)
    {
        await using var host = new SeriesTestHost(decisions: new DelegateDecisionService(
            observation => ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                [new ActorDecision(observation.ActorId, (ActorAction)(1 + (observation.ActorId.Value % 9)))])));

        // Games of different length, so that the ended ones are not simply the first ones.
        host.Trainer.KeepsMessages = true;
        host.Trainer.Choose = turn => (ActorAction)(1 + (((turn.Episode * 7) + (int)(turn.Input.Span[0] * 3) + (int)turn.Input.Span[5]) % 9));
        await host.StartReadyWorkerAsync();
        var settings = TrainingDefaults.Get(learns, EnemyAmount.Fixed(1)) with { ActorSpeed = 2 };
        settings = settings with { Enemies = settings.Enemies with { Distance = 3, Speed = 1 } };
        if (learns == LearningMode.Hero)
        {
            settings = settings with { ThresholdPercent = 100, Enemies = settings.Enemies with { Brain = BrainKind.Random } };
        }

        TrainingStageSettings crowded = new(5, 5, 1500, 6, WithEnemies: true, EnemyCount: Typed);
        TrainingStageSettings roomy = new(10, 10, 1100, 6, WithEnemies: true, EnemyCount: 4);

        var id = await host.StartTrainingAsync(new StartTrainingCommand(settings, Seed, [crowded, roomy]));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var stages = (await host.GetTrainingAsync(id)).Stages;
        var (ended, brokenOff) = GetEpisodes(Assert.ContainsSingle(host.Trainer.Sessions));
        var map = settings.GetMap(crowded);
        Assert.AreEqual(Typed, map.EnemyCount);
        Assert.IsGreaterThan(1000, ended[0].Count);
        Assert.AreSequenceEqual(ended.Select(own => (long)own.Count), stages.Select(stage => stage.Episodes));

        var expected = ended[0].Count(HasFewer);
        Assert.IsInRange(1, ended[0].Count - 1, expected);
        Assert.IsTrue(brokenOff[0].Exists(HasFewer), "No game that was broken off has fewer: a wrong count would not be seen.");
        Assert.AreNotEqual(expected, Enumerable.Range(1, ended[0].Count).Count(HasFewer), "The first ones give the same.");
        Assert.AreSequenceEqual([expected, 0L], stages.Select(stage => stage.GamesWithFewerEnemies));

        bool HasFewer(int number) => MapGenerator.Generate(map, EpisodeSeed.DeriveForTraining(Seed, number)).Objects
            .Count(item => item.Kind == GridObjectKind.Enemy) < Typed;
    }

    /// <summary>
    /// The numbers of the episodes of every stage, from the rule that the next one starts where one has ended, in the order of the
    /// games. Every episode has a decision, because the hero acts first and learns.
    /// </summary>
    private static (List<int>[] Ended, List<int>[] BrokenOff) GetEpisodes(TestTrainer.Session session)
    {
        var ended = session.Stages.Select(_ => new List<int>()).ToArray();
        var brokenOff = session.Stages.Select(_ => new List<int>()).ToArray();
        var last = 0;
        foreach (var stage in session.Messages.GroupBy(message => message.Stage))
        {
            var playing = Enumerable.Range(0, session.Stages[stage.Key - 1].Games).Select(_ => ++last).ToArray();
            foreach (var message in stage)
            {
                foreach (var game in message.Completed.Where(item => item.Ended).Select(item => item.Game).Distinct().Order())
                {
                    ended[stage.Key - 1].Add(playing[game]);
                    playing[game] = ++last;
                }
            }

            brokenOff[stage.Key - 1].AddRange(playing);
        }

        return (ended, brokenOff);
    }
}
