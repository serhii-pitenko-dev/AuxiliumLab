using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Features.Training.Experiments;
using AiSandBox.UI.Web.Features.Training.Start;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0022, requirements 15 to 19, without a page.</summary>
[TestClass]
public sealed class ExperimentTableTests
{
    private readonly ExperimentTable table = new();

    /// <summary>AC-20: 2 of 3 stages with a higher success is behind all that have 3 of 3; what has not completed is at the end.</summary>
    [TestMethod]
    public void SuccessSortsByStagesFirstAndKeepsTheRestAtTheEnd()
    {
        table.Show(CreateKnown());
        Assert.AreSequenceEqual([1, 2, 3, 4, 5, 6, 7], GetOrder());
        Assert.AreSequenceEqual(
            ["70.0%", "75.0%", "90.0%", "95.0%", "—", "—", "70.0%"], GetTexts(ExperimentTable.FoundExitsKey));
        Assert.AreSequenceEqual(
            ["3 of 3", "3 of 3", "2 of 3, ended early", "1 of 3", "0 of 3", "0 of 3", "3 of 3"], GetTexts(ExperimentTable.StagesKey));
        Assert.AreSequenceEqual(
            ["Completed", "Completed", "Completed", "Failed", "Running, stage 1 of 3", "Queued", "Completed"],
            GetTexts(ExperimentTable.StateKey));

        table.SortBy(ExperimentTable.FoundExitsKey);
        Assert.AreSequenceEqual([2, 1, 7, 3, 4, 5, 6], GetOrder());
        Assert.AreEqual("descending", GetDirection(ExperimentTable.FoundExitsKey));
        Assert.AreEqual("none", GetDirection(ExperimentTable.VariantKey));

        table.SortBy(ExperimentTable.FoundExitsKey);
        Assert.AreSequenceEqual([3, 1, 7, 2, 4, 5, 6], GetOrder());
        Assert.AreEqual("ascending", GetDirection(ExperimentTable.FoundExitsKey));
    }

    /// <summary>Fewer steps are better, so they are first.</summary>
    [TestMethod]
    public void StepsSortLikeTheSuccess()
    {
        table.Show(CreateKnown());

        table.SortBy(ExperimentTable.StepsKey);
        Assert.AreSequenceEqual([1, 7, 2, 3, 4, 5, 6], GetOrder());
        Assert.AreEqual("ascending", GetDirection(ExperimentTable.StepsKey));

        table.SortBy(ExperimentTable.StepsKey);
        Assert.AreSequenceEqual([3, 2, 1, 7, 4, 5, 6], GetOrder());
    }

    [TestMethod]
    public void OrderStaysWhenNewDataComes()
    {
        table.Show(CreateKnown());
        table.SortBy(ExperimentTable.FoundExitsKey);
        table.SortBy(ExperimentTable.FoundExitsKey);

        var experiment = CreateKnown();
        table.Show(experiment with
        {
            Variants =
            [
                .. experiment.Variants.Select(item => item.Variant == 5
                    ? item with { Training = ExperimentData.Training(5, TrainingStates.Completed, 3, 0.1, steps: 9) }
                    : item),
            ],
        });

        Assert.AreSequenceEqual([3, 5, 1, 7, 2, 4, 6], GetOrder());
    }

    /// <summary>A setting sorts by its number, a brain by its name. Here variants of every state have a value.</summary>
    [TestMethod]
    public void SettingsSortByTheirValue()
    {
        decimal[] rewards = [10, 9, 0.5m, 9];
        table.Show(ExperimentData.Create(
            [VaryingSettings.ExitReward],
            [.. rewards.Select((reward, index) =>
                (index + 1, ExperimentData.Training(index + 1, TrainingStates.Queued) with { ExitReward = reward }))]));
        Assert.AreSequenceEqual(["10", "9", "0.5", "9"], GetTexts(VaryingSettings.ExitReward));

        table.SortBy(VaryingSettings.ExitReward);
        Assert.AreSequenceEqual([3, 2, 4, 1], GetOrder());
        table.SortBy(VaryingSettings.ExitReward);
        Assert.AreSequenceEqual([1, 2, 4, 3], GetOrder());
    }

    /// <summary>AC-20: both show 33.3%, but 333 of 1,000 is more than 332 of 997.</summary>
    [TestMethod]
    public void BestIsFoundByTheExactShares()
    {
        ShowSuccesses(332.0 / 997, 333.0 / 1000);
        Assert.AreSequenceEqual(["33.3%", "33.3%"], GetTexts(ExperimentTable.FoundExitsKey));
        Assert.AreSequenceEqual([2], GetBest(ExperimentTable.FoundExitsKey));

        ShowSuccesses(0.5, 500.0 / 1000, 0.25);
        Assert.AreSequenceEqual([1, 2], GetBest(ExperimentTable.FoundExitsKey));

        ShowSuccesses(0.5);
        Assert.IsEmpty(GetBest(ExperimentTable.FoundExitsKey));
    }

    /// <summary>A variant that ended early or failed is never the best, and does not count as the second full one.</summary>
    [TestMethod]
    public void BestIsOnlyAmongVariantsWithAllStages()
    {
        table.Show(CreateKnown());
        Assert.AreSequenceEqual([2], GetBest(ExperimentTable.FoundExitsKey));

        var experiment = CreateKnown();
        table.Show(experiment with { Variants = [experiment.Variants[0], .. experiment.Variants.Skip(2).Take(4)] });
        Assert.IsEmpty(GetBest(ExperimentTable.FoundExitsKey));
    }

    [TestMethod]
    public void EachSideHasItsOwnBestWhenBothLearn()
    {
        TrainingSideDto[] both =
        [
            new(ActorSides.Hero, 1, HasUsableModel: true, SeesEnemies: true),
            new(ActorSides.Enemy, 1, HasUsableModel: true, SeesEnemies: true),
        ];
        table.Show(Create(
            ExperimentData.Training(1, TrainingStates.Completed, 3, 0.6, 0.2) with { Sides = both },
            ExperimentData.Training(2, TrainingStates.Completed, 3, 0.4, 0.5) with { Sides = both }));

        Assert.AreSequenceEqual([1], GetBest(ExperimentTable.FoundExitsKey));
        Assert.AreSequenceEqual([2], GetBest(ExperimentTable.CatchesKey));
        table.SortBy(ExperimentTable.CatchesKey);
        Assert.AreSequenceEqual([2, 1], GetOrder());
    }

    [TestMethod]
    public void EnemiesThatCatchEveryHeroHaveNoStepsToTheExit()
    {
        TrainingSideDto[] enemies = [new(ActorSides.Enemy, 1, HasUsableModel: true, SeesEnemies: true)];
        table.Show(Create(
            ExperimentData.Training(1, TrainingStates.Completed, 3, 0.1, 0.9, 20) with { Sides = enemies },
            ExperimentData.Training(2, TrainingStates.Completed, 3, 0, 1) with { Sides = enemies }));

        Assert.DoesNotContain(ExperimentTable.FoundExitsKey, table.Columns.Select(column => column.Key));
        Assert.AreSequenceEqual(["90.0%", "100.0%"], GetTexts(ExperimentTable.CatchesKey));
        Assert.AreSequenceEqual(["20.0", "—"], GetTexts(ExperimentTable.StepsKey));
        Assert.AreSequenceEqual([2], GetBest(ExperimentTable.CatchesKey));
    }

    /// <summary>AC-21: each setting that changes the game is named, and no other.</summary>
    [TestMethod]
    public void OnlySettingsOfTheGameAreDifferentConditions()
    {
        foreach (var setting in VaryingField.Settings)
        {
            var (one, other) = (Change(CreateFull(1), setting, 1), Change(CreateFull(2), setting, 2));
            var experiment = ExperimentData.Create([setting], [(1, one), (2, other)]);
            var isOfGame = experiment.GameSettings.Count == 1;

            Assert.AreSequenceEqual(
                isOfGame ? [setting] : Array.Empty<string>(), ExperimentTable.GetDifferentConditions(experiment), setting);
            Assert.AreEqual(isOfGame, ExperimentTexts.GetConditionsRemark(experiment)?.EndsWith(
                $": {SettingTexts.GetVaryingLabel(setting)}.", StringComparison.Ordinal) == true, setting);

            // Equal values, and only one that is left.
            Assert.IsNull(ExperimentTexts.GetConditionsRemark(ExperimentData.Create([setting], [(1, one), (2, one)])), setting);
            Assert.IsNull(ExperimentTexts.GetConditionsRemark(ExperimentData.Create([setting], [(2, other)], 2)), setting);
        }
    }

    /// <summary>AC-21: two values that give 9 enemies in every stage.</summary>
    [TestMethod]
    public void ValueOfTheEnemiesCountsOnlyWithAnotherNumber()
    {
        var one = CreateFull(1) with { Enemies = CreateFull(1).Enemies with { Value = 1m } };
        var other = one with { Enemies = one.Enemies with { Value = 1.01m } };
        Assert.IsNull(ExperimentTexts.GetConditionsRemark(ExperimentData.Create([VaryingSettings.EnemyValue], [(1, one), (2, other)])));
    }

    /// <summary>AC-21 and AC-5: the radius of a model is no setting, but it counts and is shown.</summary>
    [TestMethod]
    public void RadiusOfAModelCountsAndStandsAtTheBrain()
    {
        var one = CreateFull(1) with { Brain = Brains.TrainedModel, ModelId = 3, ModelName = "Scout", VisionRadius = 3 };
        var other = one with { ModelId = 5, VisionRadius = 5 };
        var simple = one with { Brain = "GoRight", ModelId = null, ModelName = null, VisionRadius = 7 };
        var experiment = ExperimentData.Create([VaryingSettings.ActorBrain], [(1, simple), (2, one), (3, other)]);
        table.Show(experiment);

        Assert.AreSequenceEqual(
            [VaryingSettings.ActorBrain, VaryingSettings.VisionRadius], ExperimentTable.GetDifferentConditions(experiment));
        var column = table.Columns.Single(item => item.Key == VaryingSettings.ActorBrain);
        Assert.AreSequenceEqual(["Go right", "Scout", "Scout"], table.Rows.Select(column.GetText));
        Assert.AreSequenceEqual([null, "Vision radius: 3 cells", "Vision radius: 5 cells"], table.Rows.Select(column.GetNote));

        // Two models are two conditions, also with the same name and radius.
        Assert.AreSequenceEqual(
            [VaryingSettings.ActorBrain],
            ExperimentTable.GetDifferentConditions(
                ExperimentData.Create([VaryingSettings.ActorBrain], [(1, one), (2, one with { ModelId = 5 })])));
    }

    /// <summary>Requirement 16: from a variant that is left, and the radius of those without a model.</summary>
    [TestMethod]
    public void CommonSettingsLeaveOutWhatVaries()
    {
        var model = CreateFull(2) with { Brain = Brains.TrainedModel, ModelId = 3, ModelName = "Scout", VisionRadius = 3 };
        var simple = model with { Brain = "GoRight", ModelId = null, ModelName = null, VisionRadius = 7 };
        var lines = Get([VaryingSettings.ActorBrain, VaryingSettings.EnemySpeed], model, simple);

        Assert.AreEqual("7 cells, without a model", lines[SettingTexts.VisionRadius.Label]);
        Assert.DoesNotContain(SettingTexts.BrainOfHero.Label, lines.Keys);
        Assert.DoesNotContain(SettingTexts.EnemySpeed.Label, lines.Keys);
        Assert.AreEqual("3 per 10x10 by side", lines[SettingTexts.EnemyValue.Label]);
        Assert.AreEqual("9223372036854775807", lines["Seed"]);

        Assert.DoesNotContain(SettingTexts.VisionRadius.Label, Get([VaryingSettings.ActorBrain], model).Keys);

        var without = Get([VaryingSettings.ExitReward], TestData.CreateTraining(1, TrainingStates.Queued));
        Assert.AreEqual("none", without["Enemies"]);
        Assert.DoesNotContain(SettingTexts.EnemySpeed.Label, without.Keys);

        static Dictionary<string, string> Get(string[] varying, params TrainingDto[] trainings) =>
            ExperimentTexts.GetCommonSettings(
                ExperimentData.Create(varying, [.. trainings.Select((training, index) => (index + 2, training))], 4), TimeZoneInfo.Utc)
                .ToDictionary(line => line.Label, line => line.Value);
    }

    [TestMethod]
    public void StagesShowRangesOfWhatFollowsFromTheVaryingSettings()
    {
        var one = CreateFull(1);
        var other = one with { Stages = [.. one.Stages.Select(stage => stage with { EnemyCount = 3 })] };
        var experiment = ExperimentData.Create([VaryingSettings.EnemyValue], [(1, one), (2, other)]);

        Assert.AreEqual("3 to 9", ExperimentTexts.GetEnemyCount(experiment, 0));
        Assert.AreEqual("8", ExperimentTexts.GetStageValue(experiment, 0, stage => stage.Games));
        Assert.AreEqual("9 (typed)", ExperimentTexts.GetEnemyCount(
            ExperimentData.Create(
                [VaryingSettings.ExitReward],
                [(1, one with { Stages = [one.Stages[0] with { IsEnemyCountTyped = true }] })]),
            0));
    }

    [TestMethod]
    [DataRow(new[] { 1, 2, 3 }, null)]
    [DataRow(new[] { 1, 3 }, "Variant 2 was deleted.")]
    [DataRow(new[] { 2 }, "Variants 1 and 3 were deleted.")]
    public void GapIsNamed(int[] left, string? expected) => Assert.AreEqual(expected, ExperimentTexts.GetGap(ExperimentData.Create(
        [VaryingSettings.ExitReward],
        [.. left.Select(variant => (variant, ExperimentData.Training(variant, TrainingStates.Queued)))],
        3)));

    /// <summary>AC-22: what Host has calculated by hand there. The page only rounds it.</summary>
    [TestMethod]
    [DataRow(420.0, "roughly 7 min")]
    [DataRow(360.0, "roughly 6 min")]
    [DataRow(0.0, "roughly less than a minute")]
    [DataRow(null, "not known yet")]
    public void TimeLeftIsRounded(double? seconds, string expected)
    {
        Assert.AreEqual(
            $"Time left for the whole experiment: {expected}.", TimeLeftText.GetExperiment(new ExperimentTimeLeftDto(seconds)));
        Assert.IsNull(TimeLeftText.GetExperiment(null));
    }

    /// <summary>Requirement 12.</summary>
    [TestMethod]
    public void QuestionOfStopNamesBothGroups()
    {
        Assert.AreEqual(
            "Stop experiment Exits? Variants 3 and 4 wait or run and will be deleted with all their data and models. "
            + "Variants 1 and 2 have ended and are kept. A variant that ends by itself until then is kept too. This cannot be undone.",
            Ask(TrainingStates.Completed, TrainingStates.Failed, TrainingStates.Running, TrainingStates.Queued));
        Assert.Contains(
            "Variant 2 waits or runs and will be deleted with all its data and models. Variant 1 has ended and is kept.",
            Ask(TrainingStates.Completed, TrainingStates.Running));
        Assert.Contains(
            "nothing would be left and the experiment would be deleted too", Ask(TrainingStates.Running, TrainingStates.Queued));

        static string Ask(params string[] states) => ExperimentTexts.GetStopQuestion(Create(
            [.. states.Select((state, index) => ExperimentData.Training(index + 1, state))]));
    }

    /// <summary>1 and 2 full, 2 below its threshold; 3 ended early; 4 failed after stage 1; 5 runs; 6 waits; 7 is equal to 1.</summary>
    private static ExperimentDto CreateKnown()
    {
        var second = ExperimentData.Training(2, TrainingStates.Completed, 3, 0.75, steps: 40);
        return Create(
            ExperimentData.Training(1, TrainingStates.Completed, 3, 0.7, steps: 30),
            second with
            {
                ThresholdNotReached = true,
                Stages = [.. second.Stages.Select(stage => stage with { State = TrainingStageStates.NotReached })],
            },
            ExperimentData.Training(3, TrainingStates.Completed, 2, 0.9, steps: 10) with { ThresholdNotReached = true },
            ExperimentData.Training(4, TrainingStates.Failed, 1, 0.95, steps: 5),
            ExperimentData.Training(5, TrainingStates.Running),
            ExperimentData.Training(6, TrainingStates.Queued),
            ExperimentData.Training(7, TrainingStates.Completed, 3, 0.7, steps: 30));
    }

    private static ExperimentDto Create(params TrainingDto[] trainings) => ExperimentData.Create(
        [VaryingSettings.ExitReward], [.. trainings.Select((training, index) => (index + 1, training))]);

    /// <summary>A training in which every setting of requirement 4 has a value, with 9 enemies in its stage.</summary>
    private static TrainingDto CreateFull(long id) => TestData.CreateTraining(
        id, TrainingStates.Completed, TestData.CreateStage(3, TrainingStageStates.Finished, 10_000, 0.5) with
        {
            Number = 1, WithEnemies = true, EnemyCount = 9,
        }) with
    {
        Brain = "GoRight",
        LearningsPerPhase = 3,
        CaughtPenalty = -1,
        Enemies = new EnemiesDto
        {
            Way = "Per10x10BySide", Value = 3, Count = null, Distance = 5, Speed = 2, VisionRadius = 5, Brain = "Chaser",
        },
        EnemyRewards = TestData.EnemyRewards,
    };

    private static TrainingDto Change(TrainingDto training, string setting, int value)
    {
        var rewards = training.EnemyRewards!;
        return setting switch
        {
            VaryingSettings.BlockSharePercent => training with { BlockSharePercent = value },
            VaryingSettings.ActorSpeed => training with { ActorSpeed = value },
            VaryingSettings.VisionRadius => training with { VisionRadius = value },
            VaryingSettings.ActorBrain => training with { Brain = value == 1 ? "GoRight" : "Random" },
            VaryingSettings.ThresholdPercent => training with { ThresholdPercent = value },
            VaryingSettings.LearningsPerPhase => training with { LearningsPerPhase = value },
            VaryingSettings.ExitReward => training with { ExitReward = value },
            VaryingSettings.CaughtPenalty => training with { CaughtPenalty = -value },
            VaryingSettings.Penalty => training with { Penalty = -value },
            VaryingSettings.WallPenalty => training with { WallPenalty = -0.0001m * value },
            VaryingSettings.EnemyValue => training with
            {
                Enemies = training.Enemies with { Value = value },
                Stages = [.. training.Stages.Select(stage => stage with { EnemyCount = 3 * value })],
            },
            VaryingSettings.EnemyDistance => training with { Enemies = training.Enemies with { Distance = value } },
            VaryingSettings.EnemySpeed => training with { Enemies = training.Enemies with { Speed = value } },
            VaryingSettings.EnemyVisionRadius => training with { Enemies = training.Enemies with { VisionRadius = value } },
            VaryingSettings.EnemyBrain => training with { Enemies = training.Enemies with { Brain = value == 1 ? "Chaser" : "Random" } },
            VaryingSettings.EnemyCatchReward => training with { EnemyRewards = rewards with { CatchReward = value } },
            VaryingSettings.EnemyCatchBonus => training with { EnemyRewards = rewards with { CatchBonus = value } },
            VaryingSettings.EnemyExitPenalty => training with { EnemyRewards = rewards with { ExitPenalty = -value } },
            VaryingSettings.EnemyPenalty => training with { EnemyRewards = rewards with { Penalty = -value } },
            VaryingSettings.EnemyWallPenalty => training with { EnemyRewards = rewards with { WallPenalty = -0.001m * value } },
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, null),
        };
    }

    private void ShowSuccesses(params double[] shares) => table.Show(Create(
        [.. shares.Select((share, index) => ExperimentData.Training(index + 1, TrainingStates.Completed, 3, share))]));

    private int[] GetOrder() => [.. table.Rows.Select(row => row.Variant)];

    private string[] GetTexts(string key) => [.. table.Rows.Select(table.Columns.Single(column => column.Key == key).GetText)];

    private int[] GetBest(string key)
    {
        var column = table.Columns.Single(item => item.Key == key);
        return [.. table.Rows.Where(row => table.IsBest(column, row)).Select(row => row.Variant)];
    }

    private string GetDirection(string key) => table.GetDirection(table.Columns.Single(column => column.Key == key));
}
