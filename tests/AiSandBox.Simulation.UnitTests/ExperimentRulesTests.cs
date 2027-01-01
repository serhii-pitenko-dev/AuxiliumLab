using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using static AiSandBox.Simulation.Contracts.VaryingSetting;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>What can vary in an experiment, its checks and its names (spec 0022, requirements 4, 6, 9 and 10).</summary>
[TestClass]
public sealed class ExperimentRulesTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

    private static readonly TrainingSettings Alone = TrainingSettings.GetDefaults(LearningMode.Hero, hasEnemies: false);
    private static readonly TrainingSettings Hero = TrainingSettings.GetDefaults(LearningMode.Hero, hasEnemies: true);
    private static readonly TrainingSettings Enemies = TrainingSettings.GetDefaults(LearningMode.Enemies, hasEnemies: true);
    private static readonly TrainingSettings Both = TrainingSettings.GetDefaults(LearningMode.BothInTurns, hasEnemies: true);

    /// <summary>A valid value for every setting, other than the default, in a training where it has a meaning.</summary>
    private static readonly Dictionary<VaryingSetting, (TrainingSettings Common, TrainingSettings Changed)> Changes =
        new()
        {
            [BlockSharePercent] = (Alone, Alone with { BlockSharePercent = 3 }),
            [ActorSpeed] = (Alone, Alone with { ActorSpeed = 2 }),
            [VisionRadius] = (Alone, Alone with { VisionRadius = 9 }),
            [ActorBrain] = (Enemies, Enemies with { ActorBrain = BrainKind.Random }),
            [ThresholdPercent] = (Alone, Alone with { ThresholdPercent = 77 }),
            [LearningsPerPhase] = (Both, Both with { LearningsPerPhase = 9 }),
            [ExitReward] = (Alone, Alone with { ExitReward = 5 }),
            [CaughtPenalty] = (Hero, Hero with { CaughtPenalty = -7 }),
            [Penalty] = (Alone, Alone with { Penalty = -3 }),
            [WallPenalty] = (Alone, Alone with { WallPenalty = -0.005m }),
            [EnemyValue] = (Hero, Hero with { Enemies = Hero.Enemies with { Amount = EnemyAmount.Fixed(2) } }),
            [EnemyDistance] = (Hero, Hero with { Enemies = Hero.Enemies with { Distance = 4 } }),
            [EnemySpeed] = (Hero, Hero with { Enemies = Hero.Enemies with { Speed = 1 } }),
            [EnemyVisionRadius] = (Hero, Hero with { Enemies = Hero.Enemies with { VisionRadius = 8 } }),
            [EnemyBrain] = (Hero, Hero with { Enemies = Hero.Enemies with { Brain = BrainKind.Random } }),
            [EnemyCatchReward] = (Enemies, Enemies with { EnemyRewards = new() { CatchReward = 4 } }),
            [EnemyCatchBonus] = (Enemies, Enemies with { EnemyRewards = new() { CatchBonus = 4 } }),
            [EnemyExitPenalty] = (Enemies, Enemies with { EnemyRewards = new() { ExitPenalty = -4 } }),
            [EnemyPenalty] = (Enemies, Enemies with { EnemyRewards = new() { Penalty = -4 } }),
            [EnemyWallPenalty] = (Enemies, Enemies with { EnemyRewards = new() { WallPenalty = -0.5m } }),
        };

    public static IEnumerable<VaryingSetting> All => Enum.GetValues<VaryingSetting>();

    [TestMethod]
    [DataRow(LearningMode.Hero, false, "ThresholdPercent ExitReward Penalty WallPenalty")]
    [DataRow(LearningMode.Hero, true,
        "ThresholdPercent ExitReward CaughtPenalty Penalty WallPenalty EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius EnemyBrain")]
    [DataRow(LearningMode.Enemies, true,
        "ActorBrain ThresholdPercent EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius "
        + "EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty")]
    [DataRow(LearningMode.BothInTurns, true,
        "LearningsPerPhase ExitReward CaughtPenalty Penalty WallPenalty EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius "
        + "EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty")]
    [DataRow(LearningMode.BothAtOnce, true,
        "ExitReward CaughtPenalty Penalty WallPenalty EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius "
        + "EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty")]
    public void OnlySettingsWithAMeaningCanVary(LearningMode learns, bool hasEnemies, string expected) => Assert.AreEqual(
        $"BlockSharePercent ActorSpeed VisionRadius {expected}",
        string.Join(' ', VaryingSettings.GetAll(learns, hasEnemies)));

    [TestMethod]
    public void RewardsPenaltiesThresholdAndPhasesDoNotChangeTheGame() => Assert.AreSequenceEqual(
        [
            BlockSharePercent, ActorSpeed, VisionRadius, ActorBrain, EnemyValue, EnemyDistance, EnemySpeed, EnemyVisionRadius,
            EnemyBrain,
        ],
        All.Where(setting => setting.ChangesGame()));

    /// <summary>The names are in the database: a renamed value could not be read any more.</summary>
    [TestMethod]
    public void SavedNamesStay() => Assert.AreEqual(
        "BlockSharePercent ActorSpeed VisionRadius ActorBrain ThresholdPercent LearningsPerPhase ExitReward CaughtPenalty Penalty "
        + "WallPenalty EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius EnemyBrain EnemyCatchReward EnemyCatchBonus "
        + "EnemyExitPenalty EnemyPenalty EnemyWallPenalty",
        string.Join(' ', All));

    [TestMethod]
    [DynamicData(nameof(All))]
    public void EverySettingCanVaryAndOnlyWhenItIsNamed(VaryingSetting setting)
    {
        var (common, changed) = Changes[setting];

        var valid = ExperimentValidator.Check(Create([setting], common, changed, common));

        Assert.AreSequenceEqual([common, changed, common], valid.Settings);
        var other = setting == BlockSharePercent ? ActorSpeed : BlockSharePercent;
        var error = GetError(Create([other], common, changed, common));
        Assert.AreEqual("Variants", error.Setting);
        if (setting is not (VisionRadius or EnemyVisionRadius))
        {
            Assert.AreSequenceEqual([2], error.Variants);
        }
    }

    [TestMethod]
    public void NumbersAndRowsAreChecked()
    {
        Assert.AreEqual("Variants", GetError(Create([ExitReward], Alone)).Setting);
        Assert.AreEqual("Variants", GetError(Create([ExitReward], [.. Enumerable.Repeat(Alone, 11)])).Setting);
        Assert.HasCount(10, ExperimentValidator.Check(Create([ExitReward], [.. Enumerable.Repeat(Alone, 10)])).Settings);
        Assert.AreEqual("VaryingSettings", GetError(Create([], Alone, Alone)).Setting);
        Assert.AreEqual("VaryingSettings", GetError(Create([ExitReward, ExitReward], Alone, Alone)).Setting);
        Assert.AreEqual("VaryingSettings", GetError(Create([(VaryingSetting)99], Alone, Alone)).Setting);
        Assert.AreEqual("VaryingSettings", GetError(Create([CaughtPenalty], Alone, Alone)).Setting);
    }

    /// <summary>AC-5: the radius of a model is none of the settings that differ.</summary>
    [TestMethod]
    public void RadiusCountsOnlyWithoutAModel()
    {
        var model = Enemies with { ActorBrain = BrainKind.TrainedModel, ModelId = 1, VisionRadius = 3 };
        var simple = Enemies with { VisionRadius = 7 };

        ExperimentValidator.Check(Create([ActorBrain], simple, model, model with { ModelId = 2, VisionRadius = 5 }));
        ExperimentValidator.Check(Create([ActorBrain, VisionRadius], simple, simple with { VisionRadius = 6 }, model));
        Assert.AreEqual(
            "Variants", GetError(Create([ActorBrain], model, simple, simple with { VisionRadius = 6 })).Setting);
        Assert.AreEqual("VaryingSettings", GetError(Create([ActorBrain, VisionRadius], model, model)).Setting);
    }

    [TestMethod]
    [DataRow(EnemyWay.FixedNumber, "Enemies.Count")]
    [DataRow(EnemyWay.PercentOfCells, "Enemies.Value")]
    public void NoVariantIsWithoutEnemiesWhenTheirValueVaries(EnemyWay way, string setting)
    {
        TrainingSettings With(decimal value) => Hero with { Enemies = Hero.Enemies with { Amount = new EnemyAmount(way, value) } };

        var error = GetError(Create([EnemyValue], With(1), With(0), With(0)));

        Assert.AreEqual(setting, error.Setting);
        Assert.AreSequenceEqual([2, 3], error.Variants);
        Assert.AreEqual(
            "Variants",
            GetError(Create([EnemyValue], With(1), Hero with { Enemies = Hero.Enemies with { Amount = new(EnemyWay.Per10x10ByArea, 1) } }))
                .Setting,
            "The way is common.");
    }

    [TestMethod]
    public void FirstErrorOfEveryVariantIsNamed()
    {
        var thrown = Assert.ThrowsExactly<InvalidExperimentException>(() => ExperimentValidator.Check(Create(
            [ExitReward, Penalty],
            Alone with { ExitReward = 0 },
            Alone,
            Alone with { Penalty = 1 },
            Alone with { ExitReward = 0, Penalty = 1 },
            Alone with { ExitReward = 101 })));

        Assert.AreEqual(ErrorCodes.InvalidEpisodeSetup, thrown.Code);
        Assert.AreEqual("ExitReward: 1 4 5; Penalty: 3", string.Join(
            "; ", thrown.Errors.Select(error => $"{error.Setting}: {string.Join(' ', error.Variants)}")));
        Assert.AreEqual(
            "ExitReward is 0, but must be from 0.1 to 100. ExitReward is 101, but must be from 0.1 to 100.", thrown.Errors[0].Message);
    }

    /// <summary>AC-7: each breaks a rule of the stages that the first variant keeps.</summary>
    [TestMethod]
    [DataRow("steps of one actor", "Stages[1].MaxTurns")]
    [DataRow("steps of all", "Stages[1].MaxTurns")]
    [DataRow("room", "Stages[1].EnemyCount")]
    [DataRow("distance", "Enemies.Distance")]
    public void StagesAreCheckedForEveryVariant(string rule, string setting)
    {
        var (varying, first, second, stage) = rule switch
        {
            "steps of one actor" => (
                ActorSpeed, Alone with { ActorSpeed = 2 }, Alone with { ActorSpeed = 3 }, new TrainingStageSettings(10, 10, 100, 10_000)),
            "steps of all" => (
                EnemyValue,
                WithEnemies(5, distance: 5) with { ActorSpeed = 3 },
                WithEnemies(50, distance: 5) with { ActorSpeed = 3 },
                new TrainingStageSettings(150, 100, 100, 3000, true)),
            "room" => (
                BlockSharePercent,
                WithEnemies(1, distance: 9) with { BlockSharePercent = 0 },
                WithEnemies(1, distance: 9) with { BlockSharePercent = 20 },
                new TrainingStageSettings(10, 10, 100, 100, true, 9)),
            _ => (
                EnemyDistance, WithEnemies(1, distance: 9), WithEnemies(1, distance: 10), new TrainingStageSettings(10, 10, 100, 100, true)),
        };
        var easy = new TrainingStageSettings(20, 20, 100, 100, stage.WithEnemies);

        var error = GetError(Create([varying], first, second, first) with { Stages = [easy, stage] });

        Assert.AreEqual(setting, error.Setting);
        Assert.AreSequenceEqual([2], error.Variants);
        Assert.Contains(rule == "distance" ? "stage 2" : rule == "room" ? "stage 2" : "MaxTurns", error.Message);
    }

    /// <summary>AC-7, AC-11: the typed number replaces one that would be too high, and the stages are made once from variant 1.</summary>
    [TestMethod]
    public void StagesAreTheSameForAll()
    {
        var (few, many) = (WithEnemies(5, distance: 5), WithEnemies(50, distance: 5));
        ExperimentValidator.Check(Create([EnemyValue], few, many) with { Stages = [new(10, 10, 100, 100, true, 3)] });

        var (slow, fast) = (Alone with { ActorSpeed = 1 }, Alone with { ActorSpeed = 10 });
        Assert.AreSequenceEqual(ProposedStages.Create(30, 30, slow), ExperimentValidator.Check(Create([ActorSpeed], slow, fast)).Stages);
        Assert.AreSequenceEqual(ProposedStages.Create(30, 30, fast), ExperimentValidator.Check(Create([ActorSpeed], fast, slow)).Stages);

        // No stages can be proposed for the first one.
        var error = GetError(Create([EnemyDistance], WithEnemies(1, distance: 30), WithEnemies(1, distance: 5)));
        Assert.AreEqual("Enemies.Distance", error.Setting);
        Assert.AreSequenceEqual([1], error.Variants);
    }

    [TestMethod]
    public void EqualVariantsAreAccepted() => Assert.HasCount(
        2, ExperimentValidator.Check(Create([ExitReward], Alone with { ExitReward = 1 }, Alone with { ExitReward = 1.00m })).Settings);

    [TestMethod]
    [DataRow(1, true)]
    [DataRow(46, true)]
    [DataRow(0, false)]
    [DataRow(47, false)]
    public void NameHasItsLimits(int length, bool isValid)
    {
        var command = Create([ExitReward], Alone, Alone) with { Name = new string('a', length) };
        if (isValid)
        {
            ExperimentValidator.Check(command);
            return;
        }

        Assert.AreEqual(
            "Name", Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => ExperimentValidator.Check(command)).Setting);
    }

    /// <summary>The form will make the same names.</summary>
    [TestMethod]
    [DynamicData(nameof(ExperimentNameCase.Keys), typeof(ExperimentNameCase))]
    public void AutomaticNameLeavesOutWhatVaries(string key)
    {
        var item = ExperimentNameCase.Get(key);
        var (settings, stages) = EnemyTrainingRulesTests.GetSettings(item.Training);
        var varying = item.Varying.Split(' ').Select(Enum.Parse<VaryingSetting>).ToArray();

        var command = new StartExperimentCommand([new(settings), new(settings)], varying, 1, stages);
        var experiment = Experiment.Create(item.Id, command, ExperimentValidator.Check(command), Now);

        Assert.AreEqual(item.Name, experiment.Name);
        Assert.IsLessThanOrEqualTo(ExperimentNameCase.MaxLength, experiment.Name.Length);
    }

    private static TrainingSettings WithEnemies(int count, int distance) =>
        Hero with { Enemies = Hero.Enemies with { Amount = EnemyAmount.Fixed(count), Distance = distance } };

    private static StartExperimentCommand Create(VaryingSetting[] varying, params TrainingSettings[] variants) =>
        new([.. variants.Select(settings => new ExperimentVariant(settings))], varying, Seed: 5);

    private static ExperimentError GetError(StartExperimentCommand command) =>
        Assert.ThrowsExactly<InvalidExperimentException>(() => ExperimentValidator.Check(command)).Errors.Single();
}
