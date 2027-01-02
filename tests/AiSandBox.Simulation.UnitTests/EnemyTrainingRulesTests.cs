using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Trainings with enemies: settings, proposal, rewards and the end of the stages (spec 0014, requirements 15 to 19).</summary>
[TestClass]
public sealed class EnemyTrainingRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 8, 0, 0, TimeSpan.Zero);

    private static readonly ActorId Actor = new(7);

    private static readonly TrainingSettings Hero = Get(LearningMode.Hero);

    private static readonly TrainingSettings Enemies = Get(LearningMode.Enemies);

    private static readonly TrainingSettings InTurns = Get(LearningMode.BothInTurns);

    private static readonly TrainingSettings AtOnce = Get(LearningMode.BothAtOnce);

    private static readonly TrainingStageSettings Marked = new(20, 20, 100, 100, WithEnemies: true);

    private static readonly TrainingStageSettings Unmarked = Marked with { WithEnemies = false };

    public static IEnumerable<TestDataRow<(TrainingSettings Settings, TrainingStageSettings[]? Stages, string Setting)>> Invalid =>
    [
        Case(Hero with { Learns = 0 }, "Learns"),
        Case(Hero with { Learns = (LearningMode)5 }, "Learns"),
        Case(TrainingDefaults.Get(LearningMode.BothAtOnce, 0), "Enemies.Count"),
        Case(AtOnce with { LearningsPerPhase = 3 }, "LearningsPerPhase"),
        Case(AtOnce with { ActorBrain = BrainKind.GoRight }, "ActorBrain"),
        Case(AtOnce with { Enemies = AtOnce.Enemies with { Brain = BrainKind.Chaser } }, "Enemies.Brain"),
        Case(AtOnce with { VisionRadius = 11 }, "VisionRadius"),
        Case(AtOnce with { Enemies = AtOnce.Enemies with { VisionRadius = 11 } }, "Enemies.VisionRadius"),
        Case(AtOnce with { CaughtPenalty = null }, "CaughtPenalty"),
        Case(AtOnce with { EnemyRewards = null }, "EnemyRewards"),
        Case(AtOnce with { ThresholdPercent = 30 }, "ThresholdPercent"),
        Case(AtOnce, "Stages[1].WithEnemies", Marked, Unmarked),
        Case(TrainingDefaults.Get(LearningMode.BothInTurns, 0), "Enemies.Count"),
        Case(InTurns with { LearningsPerPhase = null }, "LearningsPerPhase"),
        Case(InTurns with { LearningsPerPhase = 0 }, "LearningsPerPhase"),
        Case(InTurns with { LearningsPerPhase = 101 }, "LearningsPerPhase"),
        Case(Hero with { LearningsPerPhase = 3 }, "LearningsPerPhase"),
        Case(Enemies with { LearningsPerPhase = 3 }, "LearningsPerPhase"),
        Case(InTurns with { ActorBrain = BrainKind.GoRight }, "ActorBrain"),
        Case(InTurns with { Enemies = InTurns.Enemies with { Brain = BrainKind.Chaser } }, "Enemies.Brain"),
        Case(InTurns with { VisionRadius = 11 }, "VisionRadius"),
        Case(InTurns with { Enemies = InTurns.Enemies with { VisionRadius = 11 } }, "Enemies.VisionRadius"),
        Case(InTurns with { CaughtPenalty = null }, "CaughtPenalty"),
        Case(InTurns with { EnemyRewards = null }, "EnemyRewards"),
        Case(InTurns with { ThresholdPercent = 30 }, "ThresholdPercent"),
        Case(InTurns, "Stages[1].WithEnemies", Marked, Unmarked),
        Case(TrainingDefaults.Get(LearningMode.Enemies, 0), "Enemies.Count"),
        Case(With(new TrainingEnemySettings { Amount = EnemyAmount.Fixed(51) }), "Enemies.Count"),
        Case(With(new TrainingEnemySettings { Amount = EnemyAmount.Fixed(-1) }), "Enemies.Count"),
        Case(With(Hero.Enemies with { Distance = 0 }), "Enemies.Distance"),
        Case(With(Hero.Enemies with { Speed = 11 }), "Enemies.Speed"),
        Case(With(Hero.Enemies with { VisionRadius = 101 }), "Enemies.VisionRadius"),
        Case(With(new TrainingEnemySettings { Speed = 0 }) with { CaughtPenalty = null }, "Enemies.Speed"),
        Case(With(Hero.Enemies with { Brain = null }), "Enemies.Brain"),
        Case(With(Hero.Enemies with { Brain = BrainKind.GoRight }), "Enemies.Brain"),
        Case(With(Hero.Enemies with { Brain = BrainKind.TrainedModel }), "Enemies.ModelId"),
        Case(With(Hero.Enemies with { ModelId = 1 }), "Enemies.ModelId"),
        Case(Hero with { ActorBrain = BrainKind.GoRight }, "ActorBrain"),
        Case(Hero with { ModelId = 1 }, "ModelId"),
        Case(Hero with { VisionRadius = 11 }, "VisionRadius"),
        Case(Hero with { ExitReward = null }, "ExitReward"),
        Case(Hero with { CaughtPenalty = null }, "CaughtPenalty"),
        Case(Hero with { CaughtPenalty = 0.01m }, "CaughtPenalty"),
        Case(Hero with { ThresholdPercent = null }, "ThresholdPercent"),
        Case(Hero with { EnemyRewards = new EnemyRewardSettings() }, "EnemyRewards"),
        Case(new TrainingSettings { CaughtPenalty = -1 }, "CaughtPenalty"),
        Case(Enemies with { ActorBrain = null }, "ActorBrain"),
        Case(Enemies with { ActorBrain = BrainKind.Chaser }, "ActorBrain"),
        Case(Enemies with { ActorBrain = BrainKind.TrainedModel }, "ModelId"),
        Case(Enemies with { Enemies = Enemies.Enemies with { Brain = BrainKind.Chaser } }, "Enemies.Brain"),
        Case(Enemies with { Enemies = Enemies.Enemies with { VisionRadius = 11 } }, "Enemies.VisionRadius"),
        Case(Enemies with { VisionRadius = 101 }, "VisionRadius"),
        Case(Enemies with { ExitReward = 1 }, "ExitReward"),
        Case(Enemies with { CaughtPenalty = -1 }, "CaughtPenalty"),
        Case(Enemies with { Penalty = -1 }, "Penalty"),
        Case(Enemies with { EnemyRewards = null }, "EnemyRewards"),
        Case(Enemies with { EnemyRewards = new() { CatchReward = 0.09m } }, "EnemyRewards.CatchReward"),
        Case(Enemies with { EnemyRewards = new() { CatchBonus = -0.01m } }, "EnemyRewards.CatchBonus"),
        Case(Enemies with { EnemyRewards = new() { CatchBonus = 0.001m } }, "EnemyRewards.CatchBonus"),
        Case(Enemies with { EnemyRewards = new() { ExitPenalty = 0.01m } }, "EnemyRewards.ExitPenalty"),
        Case(Enemies with { EnemyRewards = new() { Penalty = -100.01m } }, "EnemyRewards.Penalty"),
        Case(new TrainingSettings(), "Stages[1].WithEnemies", Unmarked, Marked),
        Case(Enemies, "Stages[1].WithEnemies", Marked, Unmarked),
        Case(Hero, "Stages", Unmarked, Unmarked),
        Case(With(Hero.Enemies with { Distance = 20 }), "Enemies.Distance", Unmarked, Marked),

        // The hero alone is within its limit, and so are the enemies; all together have 100,100 steps (13 in a turn).
        Case(With(Hero.Enemies with { Amount = EnemyAmount.Fixed(5) }), "Stages[1].MaxTurns", Unmarked, Marked with { MaxTurns = 7700 }),
        Case(
            Enemies with { ActorSpeed = 1, Enemies = Enemies.Enemies with { Amount = EnemyAmount.Fixed(1), Speed = 3 } },
            "Stages[0].MaxTurns",
            Marked with { MaxTurns = 6667 }),

        // Both sides learn, so each has its limit.
        Case(
            InTurns with { ActorSpeed = 1, Enemies = InTurns.Enemies with { Amount = EnemyAmount.Fixed(1), Speed = 3 } },
            "Stages[0].MaxTurns",
            Marked with { MaxTurns = 6667 }),
        Case(
            InTurns with { ActorSpeed = 3, Enemies = InTurns.Enemies with { Amount = EnemyAmount.Fixed(1), Speed = 1 } },
            "Stages[0].MaxTurns",
            Marked with { MaxTurns = 6667 }),
    ];

    [TestMethod]
    [DynamicData(nameof(Invalid))]
    public void SettingThatDoesNotFitIsRefused(
        (TrainingSettings Settings, TrainingStageSettings[]? Stages, string Setting) item) =>
        Assert.AreEqual(
            item.Setting,
            Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(item.Settings, item.Stages)).Setting);

    /// <summary>The side that does not learn has the limits of an episode, and its steps count only in the sum.</summary>
    [TestMethod]
    public void LimitsOfTheOpponentAreThoseOfAnEpisode()
    {
        Create(With(Hero.Enemies with { VisionRadius = 100 }), [Marked]);
        Create(With(Hero.Enemies with { VisionRadius = EpisodeLimits.WholeMapVision }), [Marked]);
        Create(Enemies with { VisionRadius = 100, ActorSpeed = 10 }, [Marked with { MaxTurns = 5000 }]);
        Create(
            With(Hero.Enemies with { Amount = EnemyAmount.Fixed(1), Speed = 10 }) with { ActorSpeed = 2 }, [Marked with { MaxTurns = 8333 }]);
    }

    [TestMethod]
    public void WithoutEnemiesTheirOtherSettingsAreSavedAsTheDefaults()
    {
        var training = Create(
            new TrainingSettings
            {
                Enemies = new TrainingEnemySettings
                {
                    Distance = 9, Speed = 7, VisionRadius = 3, Brain = BrainKind.TrainedModel, ModelId = 5,
                },
            },
            null);

        Assert.AreEqual(new TrainingSettings(), training.Settings);
        Assert.AreEqual((0, null), (training.HeroLearnings, training.EnemyLearnings));
    }

    [TestMethod]
    [DataRow(LearningMode.Hero, 5, 5, "10x10 3000 200 False, 10x10 10000 200 True, 20x20 10000 400 True, 30x30 10000 600 True")]
    [DataRow(LearningMode.Hero, 5, 10, "10x10 3000 200 False, 20x20 10000 400 True, 30x30 10000 600 True")]
    [DataRow(LearningMode.Enemies, 5, 20, "30x30 30000 600 True")]
    [DataRow(LearningMode.Enemies, 5, 5, "10x10 30000 200 True, 20x20 30000 400 True, 30x30 30000 600 True")]
    public void ProposalHasTheStagesThatTheEnemiesFitInto(LearningMode learns, int count, int distance, string expected)
    {
        var settings = TrainingDefaults.Get(learns, count);
        settings = settings with { Enemies = settings.Enemies with { Distance = distance } };

        var training = Create(settings, null);

        Assert.AreEqual(expected, string.Join(", ", training.Stages.Select(stage => stage.Settings)
            .Select(stage => $"{stage.Width}x{stage.Height} {stage.Episodes} {stage.MaxTurns} {stage.WithEnemies}")));
    }

    [TestMethod]
    public void ProposalLowersTheTurnsToTheStepsOfAllActors()
    {
        var stages = ProposedStages.Create(150, 100, TrainingDefaults.Get(LearningMode.Hero, 50));

        // 100,000 / (3 + 50 x 2), rounded down. Without enemies only the hero counts.
        Assert.AreSequenceEqual([200, 760, 970, 970, 970], stages.Select(stage => stage.MaxTurns));
        Create(TrainingDefaults.Get(LearningMode.Hero, 50), [.. stages]);
    }

    [TestMethod]
    public void MapThatIsTooNarrowHasNoProposal()
    {
        var settings = With(Hero.Enemies with { Distance = 20 });

        Assert.AreEqual(
            "Enemies.Distance",
            Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => ProposedStages.Create(20, 100, settings)).Setting);
    }

    [TestMethod]
    public void DefaultsNeedNothingElse()
    {
        Assert.AreEqual(new TrainingSettings(), TrainingDefaults.Get(LearningMode.Hero, 0));
        Assert.AreEqual((30, -1m, 1m), (Hero.ThresholdPercent, Hero.CaughtPenalty, Hero.ExitReward));
        Assert.AreEqual(BrainKind.Chaser, Hero.Enemies.Brain);
        Assert.AreEqual((30, BrainKind.GoRight), (Enemies.ThresholdPercent, Enemies.ActorBrain));
        Assert.AreEqual(
            new EnemyRewardSettings { CatchReward = 1, CatchBonus = 0.2m, ExitPenalty = -1, Penalty = -1 },
            Enemies.EnemyRewards);
        Assert.AreEqual((3, null), (InTurns.LearningsPerPhase, InTurns.ThresholdPercent));
        Assert.AreEqual((null, null), (InTurns.ActorBrain, InTurns.Enemies.Brain));
        Create(InTurns with { LearningsPerPhase = 1 }, null);
        Create(InTurns with { LearningsPerPhase = 100 }, null);

        // The two joint modes differ in nothing else.
        Assert.AreEqual(InTurns with { Learns = LearningMode.BothAtOnce, LearningsPerPhase = null }, AtOnce);
        Create(AtOnce, null);
    }

    /// <summary>AC-16: without a threshold there is no early end, however badly a side does.</summary>
    [TestMethod]
    [DataRow(LearningMode.BothInTurns)]
    [DataRow(LearningMode.BothAtOnce)]
    public void TrainingOfBothSidesPlaysAllStagesAndMarksThemFinished(LearningMode learns)
    {
        var training = Start(Get(learns), [Marked, Marked, Marked]);

        Finish(training, won: 0, caught: 0);
        Finish(training, won: 0, caught: 0);
        Assert.AreEqual(TrainingState.Running, training.State);
        Finish(training, won: 100, caught: 0);

        Assert.AreEqual((TrainingState.Completed, false), (training.State, training.ThresholdNotReached));
        Assert.IsTrue(training.Stages.All(stage => stage is { State: TrainingStageState.Finished, IsFinished: true }));
        Assert.AreEqual((3, 3), (training.HeroModelStage, training.EnemyModelStage));
    }

    /// <summary>200 turns: a step costs the hero 1/600 and an enemy with speed 2 1/400.</summary>
    [TestMethod]
    [DataRow(ActorSide.Hero, EpisodeOutcome.ExitReached, false, 15, 0.975)]
    [DataRow(ActorSide.Hero, EpisodeOutcome.Caught, false, 15, -1.025)]
    [DataRow(ActorSide.Hero, EpisodeOutcome.TurnLimitReached, false, 600, -1)]
    [DataRow(ActorSide.Enemy, EpisodeOutcome.ExitReached, false, 10, -1.025)]
    [DataRow(ActorSide.Enemy, EpisodeOutcome.Caught, false, 10, 0.975)]
    [DataRow(ActorSide.Enemy, EpisodeOutcome.Caught, true, 10, 1.175)]
    [DataRow(ActorSide.Enemy, EpisodeOutcome.TurnLimitReached, false, 400, -1)]
    public void EpisodeSumsUpToItsEndAndItsSteps(
        ActorSide side, EpisodeOutcome outcome, bool caughtByIt, int steps, double expected)
    {
        var settings = side == ActorSide.Hero ? Hero : Enemies;
        var reward = TrainingReward.Create(side, settings, maxTurns: 200);
        var speed = settings.GetSpeed(side);
        var end = new EpisodeResult(outcome, 1, 1, 0, 1, 1)
        {
            CaughtBy = outcome != EpisodeOutcome.Caught ? null : caughtByIt ? Actor : new ActorId(8),
        };

        var sum = Enumerable.Range(0, steps).Sum(step => (double)reward.Calculate(
            Actor, ActorAction.Up, speed - (step % speed), hitWall: false, step == steps - 1 ? end : null));

        Assert.AreEqual(expected, sum, 0.0001);
    }

    [TestMethod]
    public void EveryRewardIsThatOfTheSettings()
    {
        var hero = TrainingReward.Create(
            ActorSide.Hero, Hero with { ExitReward = 3, CaughtPenalty = -5, Penalty = 0 }, 100);
        var enemy = TrainingReward.Create(
            ActorSide.Enemy,
            Enemies with { EnemyRewards = new() { CatchReward = 7, CatchBonus = 11, ExitPenalty = -13, Penalty = 0 } },
            100);
        var caught = new EpisodeResult(EpisodeOutcome.Caught, 1, 1, 0, 1, 1) { CaughtBy = Actor };
        var exit = new EpisodeResult(EpisodeOutcome.ExitReached, 1, 1, 0, 1, 1);

        Assert.AreEqual((3f, -5f), (Get(hero, exit), Get(hero, caught)));
        Assert.AreEqual((-13f, 18f), (Get(enemy, exit), Get(enemy, caught)));
        Assert.AreEqual(7f, enemy.Calculate(new ActorId(8), ActorAction.Up, 1, hitWall: false, caught));

        static float Get(TrainingReward reward, EpisodeResult end) => reward.Calculate(Actor, ActorAction.Up, 1, hitWall: false, end);
    }

    /// <summary>
    /// "+" and "-": above and below the threshold of 30%, "o": a stage without enemies with 50%, which has the threshold of 80%.
    /// </summary>
    [TestMethod]
    [DataRow("--+", "NotReached NotReached Waiting", true)]
    [DataRow("-o-+", "NotReached NotReached NotReached Waiting", true)]
    [DataRow("oo--+", "NotReached NotReached NotReached NotReached Waiting", true)]
    [DataRow("o-+-", "NotReached NotReached Reached NotReached", false)]
    [DataRow("-+o-", "NotReached Reached NotReached NotReached", false)]
    public void StageWithoutEnemiesDoesNotCountForTheEarlyEnd(string plays, string states, bool isReason)
    {
        var training = Start(Hero, [.. plays.Select(play => play == 'o' ? Unmarked : Marked)]);
        foreach (var play in plays.TakeWhile(_ => training.State == TrainingState.Running))
        {
            Finish(training, won: play == '+' ? 30 : play == '-' ? 29 : 50, caught: 0);
        }

        Assert.AreEqual((TrainingState.Completed, isReason), (training.State, training.ThresholdNotReached));
        Assert.AreEqual(states, string.Join(' ', training.Stages.Select(stage => stage.State)));
    }

    [TestMethod]
    public void EnemiesSucceedByCatching()
    {
        var training = Start(Enemies, [Marked, Marked]);

        Finish(training, won: 0, caught: 30);
        Finish(training, won: 71, caught: 29);

        Assert.AreSequenceEqual(
            [TrainingStageState.Reached, TrainingStageState.NotReached], training.Stages.Select(stage => stage.State));
    }

    [TestMethod]
    public void ModelIsThatOfTheLastStageInWhichTheSideHadLearned()
    {
        var training = Start(Enemies, [Marked, Marked]);
        Assert.AreEqual((null, 0), (training.HeroLearnings, training.EnemyLearnings));

        Finish(training, won: 0, caught: 100, learnings: 0);
        Assert.IsNull(training.EnemyModelStage);
        Finish(training, won: 0, caught: 100, learnings: 2);

        Assert.AreEqual((null, 2, 2), (training.HeroModelStage, training.EnemyModelStage, training.EnemyLearnings));
        Assert.AreEqual((null, 5), (training.GetModelRadius(ActorSide.Hero), training.GetModelRadius(ActorSide.Enemy)));
    }

    [TestMethod]
    public void OnlyTheLatestCatchesCount()
    {
        var outcomes = new StageOutcomes(enemyCount: 0);
        for (var number = 0; number < 1500; number++)
        {
            outcomes.Add(new EpisodeResult(
                number < 900 ? EpisodeOutcome.Caught : EpisodeOutcome.TurnLimitReached, 1, 1, 0, 1, 1), placedEnemies: 0);
        }

        Assert.AreEqual(
            new StageCounts(1500, 1000, 0, 0, 400) { LatestSteps = 1000, LatestCollisions = CollisionSums.Zero },
            outcomes.Counts);
    }

    /// <summary>Spec 0021, AC-18: an episode that leaves the latest ones takes its numbers with it.</summary>
    [TestMethod]
    public void OnlyTheLatestCollisionsCount()
    {
        var outcomes = new StageOutcomes(enemyCount: 0);
        for (var number = 1; number <= 1500; number++)
        {
            outcomes.Add(new EpisodeResult(EpisodeOutcome.Caught, 1, number, number % 3, 1, 1)
            {
                AllSteps = 3 * number, WalkedIntoEnemy = number % 2 == 0, EnemyStepsBlockedByEnemy = number % 5,
            }, placedEnemies: 0);
        }

        var latest = Enumerable.Range(501, 1000).ToList();
        Assert.AreEqual(latest.Sum(number => (long)number), outcomes.Counts.LatestSteps);
        Assert.AreEqual(
            new CollisionSums(
                latest.Sum(number => number % 3),
                latest.Count(number => number % 2 == 0),
                latest.Sum(number => 2L * number),
                latest.Sum(number => number % 5)),
            outcomes.Counts.LatestCollisions);
    }

    /// <summary>The form makes the same names, see TrainingFormTests.</summary>
    [TestMethod]
    [DynamicData(nameof(TrainingNameCase.Keys), typeof(TrainingNameCase))]
    public void DefaultNameIsMadeFromTheSettings(string key)
    {
        var item = TrainingNameCase.Get(key);
        var (settings, stages) = GetSettings(item);

        var name = Training.Create(999_999_999, new StartTrainingCommand(settings, 1, stages), 1, Now).Name;

        Assert.AreEqual($"{item.Name} #999999999", name);
        Assert.IsLessThanOrEqualTo(TrainingNameCase.MaxLength, item.Name.Length);
    }

    internal static (TrainingSettings Settings, TrainingStageSettings[] Stages) GetSettings(TrainingNameCase item)
    {
        var settings = TrainingDefaults.Get(Enum.Parse<LearningMode>(item.Learns), new EnemyAmount(item.Way, item.Enemies)) with
        {
            BlockSharePercent = item.BlockSharePercent,
            VisionRadius = item.HeroRadius,
            ActorSpeed = item.HeroSpeed,
        };
        settings = settings with
        {
            Enemies = settings.Enemies with { VisionRadius = item.EnemyRadius, Speed = item.EnemySpeed },
        };
        var stages = item.Sizes.Zip(item.TypedEnemies, (size, typed) => new TrainingStageSettings(
            size.Width, size.Height, 100, 1, item.Enemies > 0, typed)).ToArray();
        return (settings, stages);
    }

    /// <summary>AC-14: the 80% of a stage without enemies are not the default of a training without them.</summary>
    [TestMethod]
    public void StageWithoutEnemiesHasAThresholdOfItsOwn()
    {
        var training = Start(Hero, [Unmarked, Marked]);

        Finish(training, won: 60, caught: 0);

        Assert.AreEqual(TrainingStageState.NotReached, training.Stages[0].State);
        Assert.AreEqual(55, new TrainingSettings().ThresholdPercent);
        Assert.AreEqual((80, 30), (Hero.GetThreshold(Unmarked), Hero.GetThreshold(Marked)));
    }

    private static TrainingSettings Get(LearningMode learns) => TrainingDefaults.Get(learns, enemies: 3);

    private static TrainingSettings With(TrainingEnemySettings enemies) => Hero with { Enemies = enemies };

    private static TestDataRow<(TrainingSettings Settings, TrainingStageSettings[]? Stages, string Setting)> Case(
        TrainingSettings settings, string setting, params TrainingStageSettings[] stages) =>
        new((settings, stages.Length == 0 ? null : stages, setting));

    private static Training Create(TrainingSettings settings, TrainingStageSettings[]? stages) =>
        Training.Create(3, new StartTrainingCommand(settings, 1, stages), 1, Now);

    private static Training Start(TrainingSettings settings, TrainingStageSettings[] stages)
    {
        var training = Create(settings, stages);
        training.Start(Now);
        training.StartFirstStage(new TrainerStarted(new Dictionary<string, string>(), new Dictionary<string, string>()));
        return training;
    }

    private static void Finish(Training training, int won, int caught, int learnings = 1)
    {
        training.SetProgress(new StageCounts(100, 100, won, won, caught), TimeSpan.Zero);
        training.SetLearnings(training.Settings.Learns.GetSides().ToDictionary(side => side, _ => learnings));
        training.FinishStage(Now);
    }
}
