using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0014, AC-3, AC-16 and AC-26: limits, thresholds and the proposal of trainings with enemies, at their edges.</summary>
[TestClass]
public sealed class EnemyTrainingStagesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 8, 0, 0, TimeSpan.Zero);

    /// <summary>Requirement 19 written a second time, for every fifth size and settings of every kind.</summary>
    [TestMethod]
    [DataRow(LearningMode.Hero)]
    [DataRow(LearningMode.Enemies)]
    [DataRow(LearningMode.BothInTurns)]
    [DataRow(LearningMode.BothAtOnce)]
    public void EveryProposalFollowsTheSpec(LearningMode learns)
    {
        var refused = 0;
        foreach (var (count, speed, enemySpeed, distance) in new[]
        {
            (1, 3, 2, 5), (50, 3, 2, 5), (50, 10, 10, 9), (7, 1, 10, 10), (20, 10, 1, 50), (3, 3, 2, 100), (50, 1, 1, 1),
        })
        {
            for (var width = 10; width <= 150; width += 5)
            {
                for (var height = 10; height <= 100; height += 5)
                {
                    var settings = TrainingDefaults.Get(learns, count) with { ActorSpeed = speed };
                    settings = settings with { Enemies = settings.Enemies with { Speed = enemySpeed, Distance = distance } };
                    var where = $"{width}x{height}: {settings}";
                    if (width <= distance)
                    {
                        Assert.AreEqual(
                            "Enemies.Distance",
                            Assert.ThrowsExactly<InvalidEpisodeSetupException>(
                                () => ProposedStages.Create(width, height, settings)).Setting,
                            where);
                        continue;
                    }

                    if (count > EnemyAmount.GetLimit(width, height, distance, settings.BlockSharePercent))
                    {
                        Assert.AreEqual(
                            "Enemies.Count",
                            Assert.ThrowsExactly<InvalidEpisodeSetupException>(
                                () => ProposedStages.Create(width, height, settings)).Setting,
                            where);
                        refused++;
                        continue;
                    }

                    var expected = GetExpected(width, height, settings);

                    Assert.AreSequenceEqual(expected, ProposedStages.Create(width, height, settings), where);

                    // The proposal is accepted as it is. For the size without a list the start gives the same.
                    var created = Create(settings, expected);
                    Assert.IsTrue(created.Stages.All(stage => !stage.Settings.WithEnemies || stage.Settings.Width > distance));
                    if ((width, height) == (30, 30))
                    {
                        Assert.AreSequenceEqual(expected, Create(settings, null).Stages.Select(stage => stage.Settings));
                    }
                }
            }
        }

        Assert.IsGreaterThan(1, refused);
    }

    [TestMethod]
    public void WithDistance50OnTheLargestMapNoStageWithEnemiesIsNarrowerThan51()
    {
        var hero = TrainingDefaults.Get(LearningMode.Hero, 1);
        hero = hero with { Enemies = hero.Enemies with { Distance = 50 } };

        Assert.AreEqual(
            "10x10 False, 75x50 True, 113x75 True, 150x100 True",
            string.Join(", ", ProposedStages.Create(150, 100, hero).Select(
                stage => $"{stage.Width}x{stage.Height} {stage.WithEnemies}")));
    }

    /// <summary>100,000 steps of all actors: 1,000 x (3 + 48 x 2) are 99,000, with 50 enemies 103,000.</summary>
    [TestMethod]
    [DataRow(LearningMode.Hero)]
    [DataRow(LearningMode.Enemies)]
    [DataRow(LearningMode.BothInTurns)]
    [DataRow(LearningMode.BothAtOnce)]
    public void SumOfTheStepsIsLimited(LearningMode learns)
    {
        TrainingStageSettings[] stages = [new(20, 20, 100, 1000, WithEnemies: true)];

        Create(TrainingDefaults.Get(learns, 48), stages);
        var refused = Assert.ThrowsExactly<InvalidEpisodeSetupException>(
            () => Create(TrainingDefaults.Get(learns, 50), stages));

        Assert.AreEqual("Stages[0].MaxTurns", refused.Setting);
    }

    [TestMethod]
    public void EveryLimitIsAccepted()
    {
        TrainingStageSettings[] stages = [new(150, 100, 100, 100, WithEnemies: true)];
        var hero = TrainingDefaults.Get(LearningMode.Hero, 1);
        foreach (var enemies in new[]
        {
            hero.Enemies with { Amount = EnemyAmount.Fixed(1) }, hero.Enemies with { Amount = EnemyAmount.Fixed(50) },
            hero.Enemies with { Distance = 1 }, hero.Enemies with { Distance = 100 },
            hero.Enemies with { Speed = 1 }, hero.Enemies with { Speed = 10 },
            hero.Enemies with { VisionRadius = -1 }, hero.Enemies with { VisionRadius = 100 },
            hero.Enemies with { Brain = BrainKind.Random }, hero.Enemies with { Brain = BrainKind.TrainedModel, ModelId = 1 },
        })
        {
            Assert.AreEqual(enemies, Create(hero with { Enemies = enemies }, stages).Settings.Enemies);
        }

        foreach (var settings in new[]
        {
            hero with { CaughtPenalty = -100 }, hero with { CaughtPenalty = 0 }, hero with { ExitReward = 0.1m },
            hero with { ExitReward = 100 }, hero with { ThresholdPercent = 1 }, hero with { ThresholdPercent = 100 },
        })
        {
            Assert.AreEqual(settings, Create(settings, stages).Settings);
        }

        var learning = TrainingDefaults.Get(LearningMode.Enemies, 1);
        foreach (var settings in new[]
        {
            learning with { Enemies = learning.Enemies with { VisionRadius = 1 } },
            learning with { Enemies = learning.Enemies with { VisionRadius = 10 } },
            learning with { VisionRadius = -1 }, learning with { VisionRadius = 100 },
            learning with { ActorBrain = BrainKind.Random },
            learning with { ActorBrain = BrainKind.TrainedModel, ModelId = 1 },
            learning with
            {
                EnemyRewards = new() { CatchReward = 0.1m, CatchBonus = 0, ExitPenalty = -100, Penalty = -100 },
            },
            learning with { EnemyRewards = new() { CatchReward = 100, CatchBonus = 100, ExitPenalty = 0, Penalty = 0 } },
        })
        {
            Assert.AreEqual(settings, Create(settings, stages).Settings);
        }

        // The width is one more than the distance.
        Create(hero with { Enemies = hero.Enemies with { Distance = 9 } }, [new(10, 100, 100, 100, WithEnemies: true)]);
        Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(
            hero with { Enemies = hero.Enemies with { Distance = 10 } }, [new(10, 100, 100, 100, WithEnemies: true)]));
    }

    /// <summary>Of 1,000 episodes 29.9%, 30% and 30.1%; the wins of the other side make no difference.</summary>
    [TestMethod]
    [DataRow(299, 1000, TrainingStageState.NotReached)]
    [DataRow(300, 1000, TrainingStageState.Reached)]
    [DataRow(301, 1000, TrainingStageState.Reached)]
    [DataRow(30, 101, TrainingStageState.NotReached)]
    [DataRow(31, 103, TrainingStageState.Reached)]
    public void ThresholdIsReachedFrom30Percent(int wins, int latest, TrainingStageState expected)
    {
        foreach (var learns in new[] { LearningMode.Hero, LearningMode.Enemies })
        {
            foreach (var others in new[] { 0, latest - wins })
            {
                var training = Create(
                    TrainingDefaults.Get(learns, 1), [new(10, 10, 100, 100, WithEnemies: true)]);
                training.Start(Now);
                training.StartFirstStage(new TrainerStarted(new Dictionary<string, string>(), new Dictionary<string, string>()));
                var (won, caught) = learns == LearningMode.Hero ? (wins, others) : (others, wins);
                training.SetProgress(new StageCounts(latest + 500, latest, won, won, caught), TimeSpan.Zero);
                training.SetLearnings(learns.GetSides().ToDictionary(side => side, _ => 1));

                training.FinishStage(Now);

                Assert.AreEqual(expected, training.Stages.Single().State, $"{learns}, {others} of the others");
            }
        }
    }

    private static TrainingStageSettings[] GetExpected(int width, int height, TrainingSettings settings)
    {
        var enemies = settings.Enemies;
        var isHero = settings.Learns == LearningMode.Hero;
        var parts = Math.Min(4, Math.Max(width, height) / 10);
        var ofLearning = settings.Learns switch
        {
            LearningMode.Hero => settings.ActorSpeed,
            LearningMode.Enemies => enemies.Speed,
            _ => Math.Max(settings.ActorSpeed, enemies.Speed),
        };
        var ofAll = settings.ActorSpeed + (enemies.Count!.Value * enemies.Speed);
        var stages = new List<TrainingStageSettings>();
        if (isHero)
        {
            stages.Add(new(10, 10, 3000, Math.Min(200, 20_000 / settings.ActorSpeed), WithEnemies: false));
        }

        for (var part = 1; part <= parts; part++)
        {
            var (ofWidth, ofHeight) = (GetPart(width), GetPart(height));
            if (ofWidth > enemies.Distance
                && enemies.Count <= EnemyAmount.GetLimit(ofWidth, ofHeight, enemies.Distance, settings.BlockSharePercent))
            {
                var turns = Math.Min(20 * Math.Max(ofWidth, ofHeight), Math.Min(20_000 / ofLearning, 100_000 / ofAll));
                stages.Add(new(ofWidth, ofHeight, settings.Learns == LearningMode.Enemies ? 30_000 : 10_000, turns, WithEnemies: true));
            }

            int GetPart(int side) =>
                Math.Max(10, (int)Math.Round((decimal)side * part / parts, MidpointRounding.AwayFromZero));
        }

        return [.. stages];
    }

    private static Training Create(TrainingSettings settings, TrainingStageSettings[]? stages) =>
        Training.Create(3, new StartTrainingCommand(settings, 1, stages), 1, Now);
}
