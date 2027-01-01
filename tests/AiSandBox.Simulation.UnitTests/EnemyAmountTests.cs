using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The number of the enemies in the four ways (spec 0021, requirements 20 to 23).</summary>
[TestClass]
public sealed class EnemyAmountTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 8, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [DataRow(EnemyWay.FixedNumber, "3", new[] { 3, 3, 3, 3, 3, 3, 3 })]
    [DataRow(EnemyWay.PercentOfCells, "3", new[] { 3, 12, 27, 15, 75, 300, 450 })]
    [DataRow(EnemyWay.Per10x10ByArea, "3", new[] { 3, 12, 27, 15, 75, 300, 450 })]
    [DataRow(EnemyWay.Per10x10BySide, "3", new[] { 3, 6, 9, 7, 15, 30, 37 })]
    [DataRow(EnemyWay.PercentOfCells, "0", new[] { 0, 0, 0, 0, 0, 0, 0 })]
    [DataRow(EnemyWay.Per10x10BySide, "0", new[] { 0, 0, 0, 0, 0, 0, 0 })]
    [DataRow(EnemyWay.PercentOfCells, "50", new[] { 50, 200, 450, 250, 1250, 5000, 7500 })]
    [DataRow(EnemyWay.Per10x10BySide, "50", new[] { 50, 100, 150, 112, 250, 500, 612 })]
    public void NumberFollowsFromTheSizeOfTheMap(EnemyWay way, string value, int[] expected)
    {
        (int Width, int Height)[] sizes = [(10, 10), (20, 20), (30, 30), (50, 10), (50, 50), (100, 100), (150, 100)];
        Assert.AreSequenceEqual(expected, sizes.Select(size => Amount(way, value).GetCount(size.Width, size.Height)));
    }

    [TestMethod]
    [DataRow(EnemyWay.Per10x10BySide, "0.25", 20, 20, 1)]
    [DataRow(EnemyWay.Per10x10BySide, "0.75", 20, 20, 2)]
    [DataRow(EnemyWay.PercentOfCells, "0.5", 10, 30, 2)]
    [DataRow(EnemyWay.PercentOfCells, "0.01", 10, 10, 1)]
    [DataRow(EnemyWay.Per10x10ByArea, "0.01", 2, 1, 1)]
    [DataRow(EnemyWay.Per10x10BySide, "0.01", 10, 10, 1)]
    [DataRow(EnemyWay.PercentOfCells, "2.01", 50, 50, 50)]
    [DataRow(EnemyWay.PercentOfCells, "2.02", 50, 50, 51)]
    [DataRow(EnemyWay.Per10x10BySide, "10.09", 50, 50, 50)]
    [DataRow(EnemyWay.Per10x10BySide, "10.10", 50, 50, 51)]
    public void HalfIsRoundedUpAndAValueAboveZeroGivesOne(EnemyWay way, string value, int width, int height, int expected) =>
        Assert.AreEqual(expected, Amount(way, value).GetCount(width, height));

    /// <summary>For every size: it is accepted, and the next value is not, unless it is the largest value of all.</summary>
    [TestMethod]
    [DataRow(EnemyWay.FixedNumber)]
    [DataRow(EnemyWay.PercentOfCells)]
    [DataRow(EnemyWay.Per10x10ByArea)]
    [DataRow(EnemyWay.Per10x10BySide)]
    public void LargestValueGivesAtMostFifty(EnemyWay way)
    {
        for (var width = EpisodeLimits.MinWidth; width <= EpisodeLimits.MaxWidth; width++)
        {
            for (var height = EpisodeLimits.MinHeight; height <= EpisodeLimits.MaxHeight; height++)
            {
                var largest = new EnemyAmount(way, 1).GetLargestValue(width, height, EnemyAmount.MaxCount);
                var isPossible = new EnemyAmount(way, largest).GetCount(width, height) <= EnemyAmount.MaxCount;
                var isLargest = largest == EnemyAmount.MaxValue
                    || new EnemyAmount(way, largest + 0.01m).GetCount(width, height) > EnemyAmount.MaxCount;
                Assert.IsTrue(isPossible && isLargest, $"{way} {largest} on {width}x{height}");
            }
        }
    }

    [TestMethod]
    public void ZerosAtTheEndMakeNoDifference() =>
        Assert.AreEqual((Amount(EnemyWay.Per10x10BySide, "3"), "3s"),
            (Amount(EnemyWay.Per10x10BySide, "3.00"), Amount(EnemyWay.Per10x10BySide, "3.00").ToShortText()));

    /// <summary>AC-28: named are the field, the map, the number and the largest value. Way and value stay as they were set.</summary>
    [TestMethod]
    [DataRow((EnemyWay)9, "1", "Enemies.Way", "")]
    [DataRow(EnemyWay.FixedNumber, "1.5", "Enemies.Count", "")]
    [DataRow(EnemyWay.FixedNumber, "51", "Enemies.Count", "")]
    [DataRow(EnemyWay.PercentOfCells, "-0.01", "Enemies.Value", "")]
    [DataRow(EnemyWay.PercentOfCells, "50.01", "Enemies.Value", "")]
    [DataRow(EnemyWay.PercentOfCells, "1.234", "Enemies.Value", "")]
    [DataRow(EnemyWay.PercentOfCells, "2.02", "Enemies.Value", "gives 51 enemies on a map with 50x50, but at most 50 are possible. The largest value there is 2.01.")]
    [DataRow(EnemyWay.Per10x10BySide, "10.1", "Enemies.Value", "The largest value there is 10.09.")]
    public void PresetWithAWrongSettingIsRefused(EnemyWay way, string value, string setting, string message)
    {
        var settings = new PresetSettings
        {
            Map = new MapSettings { Width = 50, Height = 50 }, EnemyAmount = Amount(way, value),
        };

        var refused = Assert.ThrowsExactly<InvalidEpisodeSetupException>(
            () => EnemyRules.Calculate(settings.Map, settings.EnemyAmount));

        Assert.AreEqual(setting, refused.Setting);
        Assert.Contains(message, refused.Message);
    }

    [TestMethod]
    public void EveryStageHasItsOwnNumber()
    {
        TrainingStageSettings[] stages =
            [new(10, 10, 100, 100, true), new(20, 20, 100, 100), new(20, 20, 100, 100, true), new(30, 30, 100, 100, true)];

        foreach (var (way, expected) in new[]
        {
            (EnemyWay.FixedNumber, new[] { 3, 0, 3, 3 }), (EnemyWay.PercentOfCells, [3, 0, 12, 27]),
            (EnemyWay.Per10x10ByArea, [3, 0, 12, 27]), (EnemyWay.Per10x10BySide, [3, 0, 6, 9]),
        })
        {
            var settings = TrainingDefaults.Get(LearningMode.Hero, new EnemyAmount(way, 3));
            Assert.AreSequenceEqual(expected, stages.Select(settings.GetEnemyCount));
            Assert.AreEqual(ModelInputVersion.WithEnemies, settings.GetInputVersion());
        }
    }

    /// <summary>AC-28: a stage without enemies does not refuse the value.</summary>
    [TestMethod]
    public void TooManyEnemiesInOneStageAreRefusedWithItsNumber()
    {
        var settings = TrainingDefaults.Get(LearningMode.Hero, Amount(EnemyWay.PercentOfCells, "2.02"));
        TrainingStageSettings[] stages = [new(10, 10, 100, 100, true), new(50, 50, 100, 100, true), new(20, 20, 100, 100, true)];

        var refused = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(settings, stages));

        Assert.AreEqual("Enemies.Value", refused.Setting);
        Assert.Contains("51 enemies on a map of stage 2 with 50x50", refused.Message);
        Create(settings, [stages[0], stages[1] with { WithEnemies = false }, stages[2]]);
    }

    /// <summary>AC-31: 100,000 steps of all. The middle stage has 27 enemies with the speed 2, so 57 steps in a turn.</summary>
    [TestMethod]
    public void StepsAreLimitedWithTheNumberOfTheStage()
    {
        var settings = TrainingDefaults.Get(LearningMode.Hero, Amount(EnemyWay.PercentOfCells, "3")) with { ActorSpeed = 3 };
        TrainingStageSettings[] stages = [new(10, 10, 100, 1755, true), new(30, 30, 100, 1755, true), new(20, 20, 100, 1755, true)];

        Assert.AreEqual(
            "Stages[1].MaxTurns",
            Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(settings, stages)).Setting);
        Create(settings, [stages[0], stages[1] with { MaxTurns = 1754 }, stages[2]]);
        Create(settings, [stages[0], stages[1] with { WithEnemies = false }, stages[2]]);
    }

    /// <summary>
    /// AC-31. The stages are 10x10 without enemies, 10x10, 20x20 and 30x30 with 5, 22 and 49 enemies: 3, 53, 223 and 493 steps in
    /// a turn. Without a limit they have 20 turns for each cell of the side: 200, 200, 400 and 600. Only the last one is above
    /// 100,000 steps with them, so it gets 100,000 / 493 = 202.
    /// </summary>
    [TestMethod]
    public void ProposalLowersTheTurnsOfAStageByItsOwnNumber()
    {
        var settings = TrainingDefaults.Get(LearningMode.Hero, Amount(EnemyWay.PercentOfCells, "5.44"));
        settings = settings with { ActorSpeed = 3, Enemies = settings.Enemies with { Speed = 10 } };

        var stages = ProposedStages.Create(30, 30, settings);

        Assert.AreSequenceEqual([200, 200, 400, 202], stages.Select(stage => stage.MaxTurns));
        Assert.AreSequenceEqual(stages, Create(settings, null).Stages.Select(stage => stage.Settings));
    }

    [TestMethod]
    public void WayIsKeptWithTheValueZero()
    {
        var amount = Amount(EnemyWay.Per10x10BySide, "0");
        var settings = new TrainingSettings { Enemies = new TrainingEnemySettings { Amount = amount, Speed = 7 } };

        Assert.AreEqual(new TrainingEnemySettings { Amount = amount }, Create(settings, null).Settings.Enemies);
    }

    private static EnemyAmount Amount(EnemyWay way, string value) =>
        new(way, decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture));

    private static Training Create(TrainingSettings settings, TrainingStageSettings[]? stages) =>
        Training.Create(3, new StartTrainingCommand(settings, 1, stages), 1, Now);
}
