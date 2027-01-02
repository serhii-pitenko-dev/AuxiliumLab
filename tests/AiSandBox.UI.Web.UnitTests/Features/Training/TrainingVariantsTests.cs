using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Tests.Shared;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0022, requirements 1 to 10: the variants in the form, without a page.</summary>
[TestClass]
public sealed class TrainingVariantsTests
{
    /// <summary>Requirement 4, written by hand: who learns, and whether there are enemies.</summary>
    private static readonly Dictionary<(string Learns, bool HasEnemies), string[]> PossibleSettings = new()
    {
        [("Hero", false)] = "BlockSharePercent ActorSpeed VisionRadius ThresholdPercent ExitReward Penalty WallPenalty".Split(' '),
        [("Hero", true)] = ("BlockSharePercent ActorSpeed VisionRadius ThresholdPercent ExitReward CaughtPenalty Penalty WallPenalty "
            + "EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius EnemyBrain").Split(' '),
        [("Enemies", true)] = ("BlockSharePercent ActorSpeed VisionRadius ActorBrain ThresholdPercent EnemyValue EnemyDistance "
            + "EnemySpeed EnemyVisionRadius EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty").Split(' '),
        [("BothInTurns", true)] = ("BlockSharePercent ActorSpeed VisionRadius LearningsPerPhase ExitReward CaughtPenalty Penalty "
            + "WallPenalty EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius EnemyCatchReward EnemyCatchBonus EnemyExitPenalty "
            + "EnemyPenalty EnemyWallPenalty").Split(' '),
        [("BothAtOnce", true)] = ("BlockSharePercent ActorSpeed VisionRadius ExitReward CaughtPenalty Penalty WallPenalty EnemyValue "
            + "EnemyDistance EnemySpeed EnemyVisionRadius EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty "
            + "EnemyWallPenalty").Split(' '),
    };

    private readonly FakeApi api = new();
    private readonly ModelList models = new();
    private readonly TrainingForm form;
    private readonly List<(StartExperimentDto Experiment, string Key)> sent = [];

    /// <summary>10x10, 20x20 and 30x30 without enemies, and the switch is on.</summary>
    public TrainingVariantsTests()
    {
        form = new(TestData.Options, TestData.ProposedStages, new CommandSender(api, new FakeTimeProvider(TestData.Now)));
        models.Show(
        [
            TestData.Model with { VisionRadius = 3 }, TestData.Model with { Id = 5, VisionRadius = 5 },
            TestData.EnemyModel with { VisionRadius = 3 }, TestData.EnemyModel with { Id = 5, VisionRadius = 5 },
        ]);
        form.SetHasVariants(true);
        api.StartExperiment = (experiment, key, _) =>
        {
            sent.Add((experiment, key));
            return Task.FromResult(new ExperimentStartedDto(7, "Exits", 5));
        };
    }

    /// <summary>AC-1.</summary>
    [TestMethod]
    public async Task SwitchedOffTheTableCountsForNothing()
    {
        List<StartTrainingDto> trainings = [];
        api.StartTraining = (training, _, _) =>
        {
            trainings.Add(training);
            return Task.FromResult(new TrainingStartedDto(3, "Mine", 5));
        };
        form.SetHasVariants(false);
        await form.StartAsync();

        form.SetHasVariants(true);
        form.SetVariantCount(4);
        var speed = Add(VaryingSettings.ActorSpeed, 1, null, 99, 3);
        var reward = Add(VaryingSettings.ExitReward, 1, 2, 3, 4);
        Assert.AreEqual("PPO 30x30 b20 r5", form.Name);
        form.SetHasVariants(false);
        Assert.AreEqual("PPO 30x30 b20 r5 s3", form.Name);
        Assert.IsNull(form.GetVariantsError());
        Assert.IsEmpty(form.GetVariantWarnings());
        var started = await form.StartAsync();

        Assert.AreEqual(new StartedRun(3, "Mine", null), started);
        Assert.AreEqual(trainings[0] with { Stages = null }, trainings[1] with { Stages = null });
        Assert.AreSequenceEqual(trainings[0].Stages!, trainings[1].Stages!);
        Assert.IsEmpty(sent);

        form.SetHasVariants(true);
        Assert.AreSequenceEqual([speed, reward], form.Variants.Rows);
        Assert.AreSequenceEqual([1, null, 99, 3], speed.Cells.Select(cell => cell.Number));
        Assert.IsEmpty(form.Variants.Removed);
    }

    /// <summary>AC-1: what does not fit any more goes when the switch goes on, and is named.</summary>
    [TestMethod]
    public void RowsThatDoNotFitGoWhenTheSwitchGoesOnAgain()
    {
        form.SetEnemyValue(3);
        Add(VaryingSettings.EnemyValue, 1, 2);
        Add(VaryingSettings.ExitReward, 1, 2);
        Add(VaryingSettings.EnemySpeed, 1, 2);
        form.SetHasVariants(false);
        form.SetEnemyWay(EnemyWay.FixedNumber);
        Assert.HasCount(3, form.Variants.Rows);
        form.SetHasVariants(true);
        AssertRemoved([VaryingSettings.EnemyValue], [VaryingSettings.ExitReward, VaryingSettings.EnemySpeed]);

        form.SetHasVariants(false);
        form.SetEnemyValue(0);
        form.SetHasVariants(true);
        AssertRemoved([VaryingSettings.EnemySpeed], [VaryingSettings.ExitReward]);

        form.SetHasVariants(false);
        form.SetMode("Enemies");
        form.SetHasVariants(true);
        AssertRemoved([VaryingSettings.ExitReward], []);
    }

    /// <summary>AC-3, while the switch is on.</summary>
    [TestMethod]
    public void RowsThatDoNotFitGoWithTheChange()
    {
        form.SetEnemyValue(3);
        Add(VaryingSettings.EnemyValue, 1, 2);
        Add(VaryingSettings.EnemyBrain);
        Add(VaryingSettings.CaughtPenalty, -1, -2);
        Add(VaryingSettings.ThresholdPercent, 20, 30);
        form.SetMode("Enemies");
        AssertRemoved(
            [VaryingSettings.EnemyBrain, VaryingSettings.CaughtPenalty], [VaryingSettings.EnemyValue, VaryingSettings.ThresholdPercent]);

        form.RemoveVarying(form.Variants.Rows[1]);
        Assert.IsEmpty(form.Variants.Removed);
        form.SetEnemyWay(EnemyWay.PercentOfCells);
        AssertRemoved([VaryingSettings.EnemyValue], []);
    }

    /// <summary>AC-3: every change of who learns, from a table with all its settings. The lists are those of requirement 4.</summary>
    [TestMethod]
    [DataRow("Hero", 0)]
    [DataRow("Hero", 3)]
    [DataRow("Enemies", 3)]
    [DataRow("BothInTurns", 3)]
    [DataRow("BothAtOnce", 3)]
    public void ChangeOfWhoLearnsRemovesExactlyWhatDoesNotFit(string learns, int enemies)
    {
        var from = PossibleSettings[(learns, enemies > 0)];
        foreach (var next in TestData.Options.Training.Modes.Select(mode => mode.Learns).Where(next => next != learns))
        {
            form.SetEnemyValue(enemies);
            form.SetMode(learns);
            foreach (var setting in from)
            {
                Add(setting);
            }

            form.SetMode(next);

            // A side that learns needs enemies, so the form then has some.
            var to = PossibleSettings[(next, true)];
            AssertRemoved([.. from.Except(to)], [.. from.Intersect(to)]);
            Assert.AreSequenceEqual(to.Except(from), form.AvailableSettings);
            foreach (var row in form.Variants.Rows.ToList())
            {
                form.RemoveVarying(row);
            }
        }
    }

    /// <summary>AC-3: the other two changes, also from a table with all settings.</summary>
    [TestMethod]
    [DataRow("Hero")]
    [DataRow("Enemies")]
    [DataRow("BothInTurns")]
    [DataRow("BothAtOnce")]
    public void ChangeOfTheEnemiesRemovesExactlyWhatDoesNotFit(string learns)
    {
        var all = PossibleSettings[(learns, true)];
        form.SetEnemyValue(3);
        form.SetMode(learns);
        foreach (var setting in all)
        {
            Add(setting);
        }

        form.SetEnemyWay(EnemyWay.PercentOfCells);
        string[] left = [.. all.Where(setting => setting != VaryingSettings.EnemyValue)];
        AssertRemoved([VaryingSettings.EnemyValue], left);

        if (learns == "Hero")
        {
            Add(VaryingSettings.EnemyValue);
            form.SetEnemyValue(0);
            var without = PossibleSettings[(learns, false)];
            AssertRemoved([.. left.Except(without), VaryingSettings.EnemyValue], without);
        }
    }

    /// <summary>An emptied field is not "no enemies": the user is probably typing another value.</summary>
    [TestMethod]
    public void EmptyValueOfTheEnemiesRemovesNoRowAndZeroDoes()
    {
        form.SetEnemyValue(3);
        Add(VaryingSettings.EnemyDistance, 1, 2);
        form.SetEnemyValue(null);
        Assert.HasCount(1, form.Variants.Rows);
        form.SetEnemyValue(4);
        Assert.HasCount(1, form.Variants.Rows);
        form.SetEnemyValue(0);
        AssertRemoved([VaryingSettings.EnemyDistance], []);
    }

    /// <summary>
    /// AC-1 and AC-4: the common value of the enemies counts for nothing while it varies, also when it was emptied (or set to 0 where
    /// it cannot be without enemies) between off and on. So the form shows and sends the same as without this detour.
    /// </summary>
    [TestMethod]
    [DataRow("Hero", null)]
    [DataRow("Enemies", null)]
    [DataRow("Enemies", 0)]
    [DataRow("BothInTurns", null)]
    [DataRow("BothInTurns", 0)]
    [DataRow("BothAtOnce", null)]
    public async Task CommonValueOfTheEnemiesDoesNotCountWhileItVaries(string learns, int? common)
    {
        form.SetEnemyValue(3);
        form.SetMode(learns);
        (form.EnemyDistance, form.EnemyVisionRadius, form.CaughtPenalty) = (7, 6, -2);
        form.ChooseForEnemies(new BrainChoice("Random"), models);
        form.Stages[1].TypedEnemyCount = 2;
        form.Stages[2].IsMarked = false;
        Add(VaryingSettings.EnemyValue, 1, 2);
        Add(VaryingSettings.EnemySpeed, 1, 2);
        var expected = await ObserveAsync();

        form.SetHasVariants(false);
        form.SetEnemyValue(common);
        form.SetHasVariants(true);

        Assert.IsEmpty(form.Variants.Removed);
        Assert.AreEqual(expected, await ObserveAsync());

        // A new row begins with the common value of a training with enemies.
        if (learns is "Hero" or "Enemies")
        {
            Assert.AreEqual(30, Add(VaryingSettings.ThresholdPercent).Cells[0].Number);
            form.KeepThreshold();
            Assert.AreEqual(30, form.Conditions.Values.OwnThresholdPercent);
        }

        async Task<string> ObserveAsync()
        {
            await form.StartAsync();
            return JsonSerializer.Serialize(new
            {
                sent[^1].Experiment,
                form.Name,
                form.HasEnemies,
                form.HasMarks,
                form.ThresholdWithoutEnemies,
                form.ThresholdPercent,
                form.SizeOfExperiment,
                form.RemarkOfTypedNumbers,
                form.NeedsProposal,
                form.CanPropose,
                Settings = form.AvailableSettings.ToList(),
                WithEnemies = form.Stages.Select(stage => stage.WithEnemies).ToList(),
            });
        }
    }

    /// <summary>AC-1: switched off, an empty common value or 0 is sent as if there were no table, whose row has enemies.</summary>
    [TestMethod]
    [DataRow("Hero", null)]
    [DataRow("Hero", 0)]
    [DataRow("Enemies", null)]
    [DataRow("Enemies", 0)]
    public async Task SwitchedOffTheCommonValueOfTheEnemiesCounts(string learns, int? common)
    {
        List<string> trainings = [];
        api.StartTraining = (training, _, _) =>
        {
            trainings.Add(JsonSerializer.Serialize(training));
            return Task.FromResult(new TrainingStartedDto(3, "Mine", 5));
        };
        var plain = new TrainingForm(
            TestData.Options, TestData.ProposedStages, new CommandSender(api, new FakeTimeProvider(TestData.Now)));
        foreach (var filled in new[] { plain, form })
        {
            filled.SetEnemyValue(3);
            filled.SetMode(learns);
            filled.EnemyDistance = 7;
        }

        Add(VaryingSettings.EnemyValue, 1, 2);
        Add(VaryingSettings.EnemySpeed, 1, 2);
        form.SetHasVariants(false);
        plain.SetEnemyValue(common);
        form.SetEnemyValue(common);
        await plain.StartAsync();
        await form.StartAsync();

        Assert.HasCount(2, trainings);
        Assert.AreEqual(trainings[0], trainings[1]);
        Assert.AreEqual(
            (plain.HasEnemies, plain.HasMarks, plain.NeedsEnemies, plain.ThresholdPercent, plain.Name),
            (form.HasEnemies, form.HasMarks, form.NeedsEnemies, form.ThresholdPercent, form.Name));
        Assert.AreEqual(plain.GetEnemyValueError(common), form.GetEnemyValueError(common));
    }

    /// <summary>AC-6: the last proposal was without enemies, and only the variants have some.</summary>
    [TestMethod]
    public async Task ProposalHasTheValuesOfTheFirstVariantWithoutACommonValue()
    {
        form.SetEnemyValue(3);
        Add(VaryingSettings.EnemyValue, 4, 9);
        form.SetHasVariants(false);
        form.SetEnemyValue(null);
        form.SetHasVariants(true);
        List<ProposedStagesQueryDto> asked = [];

        await form.FollowSettingsAsync(query =>
        {
            asked.Add(query);
            return Task.FromResult(TestData.ProposedStages);
        });

        Assert.AreEqual(4, asked.Single().EnemyValue);
        Assert.IsFalse(form.NeedsProposal);
    }

    /// <summary>AC-7: what Host refuses of the enemies stands at its field, also without a common value.</summary>
    [TestMethod]
    public async Task RefusalOfTheEnemiesStandsAtItsFieldWithoutACommonValue()
    {
        form.SetEnemyValue(3);
        Add(VaryingSettings.EnemyValue, 1, 2);
        form.SetHasVariants(false);
        form.SetEnemyValue(null);
        form.SetHasVariants(true);
        api.StartExperiment = (_, _, _) => throw TestData.Refused("training.enemies.distance", "Not this one.");

        Assert.IsNull(await form.StartAsync());

        Assert.AreEqual("Not this one.", form.GetEnemyDistanceError(form.EnemyDistance));
        Assert.IsEmpty(form.UnplacedErrors);
    }

    /// <summary>The rules for the marks and the typed numbers hold without a common value too.</summary>
    [TestMethod]
    public void MarksAndTypedNumbersAreCheckedWhenOnlyTheVariantsHaveEnemies()
    {
        form.SetEnemyValue(3);
        Add(VaryingSettings.EnemyValue, 1, 2);
        form.SetHasVariants(false);
        form.SetEnemyValue(null);
        form.SetHasVariants(true);

        form.Stages.ToList().ForEach(stage => stage.TypedEnemyCount = 2);
        Assert.StartsWith("No effect: every stage with enemies has a typed number.", form.GetVariantsError());
        form.Stages.ToList().ForEach(stage => stage.IsMarked = false);
        Assert.AreEqual("At least one stage must have enemies.", form.GetMarksError());
    }

    /// <summary>A common 0 that does not count takes no enemies away when a mode is chosen that is possible without them.</summary>
    [TestMethod]
    public void VaryingEnemiesStayWhenOnlyTheHeroLearnsFromNowOn()
    {
        form.SetEnemyValue(3);
        form.SetMode("Enemies");
        Add(VaryingSettings.EnemyValue, 1, 2);
        Add(VaryingSettings.EnemyDistance, 3, 4);
        form.SetHasVariants(false);
        form.SetEnemyValue(0);
        form.SetHasVariants(true);

        form.SetMode("Hero");
        AssertRemoved([], [VaryingSettings.EnemyValue, VaryingSettings.EnemyDistance]);
        Assert.IsTrue(form.HasEnemies);

        // Nothing has changed in between.
        form.SetHasVariants(false);
        form.SetHasVariants(true);
        AssertRemoved([], [VaryingSettings.EnemyValue, VaryingSettings.EnemyDistance]);
    }

    /// <summary>AC-2.</summary>
    [TestMethod]
    public void NumberOfVariantsAddsAndRemovesAtTheEnd()
    {
        form.ExitReward = 1;
        form.SetVariantCount(4);
        form.AddVarying(VaryingSettings.ExitReward);
        var row = form.Variants.Rows.Single();
        AssertCells(1, 1, 1, 1);
        Assert.IsTrue(form.Varies(VaryingSettings.ExitReward));

        foreach (var (variant, value) in new decimal[] { 1, 5, 10, 10 }.Index())
        {
            form.SetNumber(row, variant, value);
        }

        form.SetVariantCount(3);
        form.SetVariantCount(5);
        AssertCells(1, 5, 10, 1, 1);
        foreach (var wrong in new int?[] { 1, 11, null })
        {
            form.SetVariantCount(wrong);
            Assert.AreEqual((wrong, 5), (form.Variants.TypedCount, form.Variants.Count));
            AssertCells(1, 5, 10, 1, 1);
        }

        form.SetVariantCount(10);
        Assert.HasCount(10, row.Cells);
        form.SetVariantCount(2);
        AssertCells(1, 5);
        form.RemoveVarying(row);
        Assert.AreEqual((1m, false), (form.ExitReward, form.Varies(VaryingSettings.ExitReward)));

        void AssertCells(params decimal?[] expected) => Assert.AreSequenceEqual(expected, row.Cells.Select(cell => cell.Number));
    }

    /// <summary>AC-3. The list is that of Host, which has its own test; without the ones that are in the table.</summary>
    [TestMethod]
    [DataRow("Hero", 0, "BlockSharePercent ActorSpeed VisionRadius ThresholdPercent ExitReward Penalty WallPenalty")]
    [DataRow("Hero", 3,
        "BlockSharePercent ActorSpeed VisionRadius ThresholdPercent ExitReward CaughtPenalty Penalty WallPenalty EnemyValue "
        + "EnemyDistance EnemySpeed EnemyVisionRadius EnemyBrain")]
    [DataRow("Enemies", 3,
        "BlockSharePercent ActorSpeed VisionRadius ActorBrain ThresholdPercent EnemyValue EnemyDistance EnemySpeed EnemyVisionRadius "
        + "EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty")]
    [DataRow("BothInTurns", 3,
        "BlockSharePercent ActorSpeed VisionRadius LearningsPerPhase ExitReward CaughtPenalty Penalty WallPenalty EnemyValue "
        + "EnemyDistance EnemySpeed EnemyVisionRadius EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty")]
    [DataRow("BothAtOnce", 3,
        "BlockSharePercent ActorSpeed VisionRadius ExitReward CaughtPenalty Penalty WallPenalty EnemyValue "
        + "EnemyDistance EnemySpeed EnemyVisionRadius EnemyCatchReward EnemyCatchBonus EnemyExitPenalty EnemyPenalty EnemyWallPenalty")]
    public void SettingsAreOfferedWhereTheyHaveAMeaning(string learns, int enemies, string expected)
    {
        form.SetEnemyValue(enemies);
        form.SetMode(learns);
        var settings = expected.Split(' ');
        Assert.AreSequenceEqual(settings, form.AvailableSettings);

        // AC-4: each varies alone: its variant has the value, and everything else is the same.
        foreach (var setting in settings)
        {
            var common = form.Conditions.Values;
            var row = Add(setting);
            if (!row.Field.IsBrain)
            {
                var number = row.Cells[1].Number!.Value is var value && value > 0 ? value + 1 : value - 0.5m;
                form.SetNumber(row, 1, number);
                Assert.AreEqual(number, row.Field.Get(form.Trainings[1]), setting);
                Assert.AreNotEqual(number, row.Field.Get(form.Trainings[0]), setting);
                Assert.AreEqual(row.Apply(common, 0), row.Field.Set(form.Trainings[1].Values, row.Cells[0].Number), setting);
            }

            Assert.DoesNotContain(setting, form.AvailableSettings);
            form.RemoveVarying(row);
        }
    }

    /// <summary>AC-4: the common field and the cell have the limits of this one place.</summary>
    [TestMethod]
    [DataRow("Hero", "BlockSharePercent", 51, "blockSharePercent")]
    [DataRow("Hero", "ActorSpeed", 11, "actorSpeed")]
    [DataRow("Hero", "VisionRadius", 11, "visionRadius")]
    [DataRow("Hero", "ThresholdPercent", 101, "thresholdPercent")]
    [DataRow("BothInTurns", "LearningsPerPhase", 101, "learningsPerPhase")]
    [DataRow("Hero", "EnemyDistance", 101, "enemies.distance")]
    [DataRow("Hero", "EnemySpeed", 11, "enemies.speed")]
    [DataRow("Hero", "EnemyVisionRadius", 101, "enemies.visionRadius")]
    public void WholeNumberHasTheLimitsOfItsField(string learns, string setting, int tooLarge, string path)
    {
        form.SetEnemyValue(3);
        form.SetMode(learns);

        Assert.AreEqual(tooLarge - 1, form.Conditions.GetLimits(setting).Max);
        Assert.AreEqual(path, VaryingField.Of(setting).Path);
    }

    /// <summary>AC-4.</summary>
    [TestMethod]
    [DataRow("ExitReward", "0", "Must be 0.1 to 100.")]
    [DataRow("ExitReward", "1.001", "Must have at most 2 decimals.")]
    [DataRow("CaughtPenalty", "1", "Must be -100 to 0.")]
    [DataRow("Penalty", "-101", "Must be -100 to 0.")]
    [DataRow("WallPenalty", "-2", "Must be -1 to 0.")]
    [DataRow("WallPenalty", "-0.00001", "Must have at most 4 decimals.")]
    [DataRow("EnemyCatchReward", "0", "Must be 0.1 to 100.")]
    [DataRow("EnemyCatchBonus", "-1", "Must be 0 to 100.")]
    [DataRow("EnemyExitPenalty", "1", "Must be -100 to 0.")]
    [DataRow("EnemyPenalty", "1", "Must be -100 to 0.")]
    [DataRow("EnemyWallPenalty", "1", "Must be -1 to 0.")]
    [DataRow("EnemyValue", "0", "Must be more than 0.")]
    [DataRow("EnemyValue", "51", "Must be 0 to 50.")]
    public void WrongNumberIsAnErrorOfItsCell(string setting, string number, string error)
    {
        form.SetEnemyValue(3);
        form.SetMode("BothInTurns");
        var value = decimal.Parse(number, System.Globalization.CultureInfo.InvariantCulture);
        var row = Add(setting);
        form.SetNumber(row, 1, value);

        Assert.IsNull(form.GetNumberError(row, 0, row.Cells[0].Number));
        Assert.AreEqual(error, form.GetNumberError(row, 1, value));
        Assert.IsNotNull(form.GetNumberError(row, 1, null));
        Assert.IsNull(form.GetNumberError(row, 2, value), "It is not there any more.");
    }

    /// <summary>A fixed number of 0 is refused too, also where the hero alone could learn without enemies.</summary>
    [TestMethod]
    public void NoEnemiesInOneVariantAreOnlyAnErrorOfTheCell()
    {
        form.SetEnemyValue(3);
        form.SetEnemyWay(EnemyWay.FixedNumber);
        var row = Add(VaryingSettings.EnemyValue, 0, 9);

        Assert.AreEqual("Must be 1 to 50.", form.GetNumberError(row, 0, 0));
        Assert.IsTrue(form.HasEnemies);
        Assert.IsFalse(form.CanPropose || form.NeedsProposal);
        Assert.IsNull(form.GetRange(training => training.GetEnemyCount(form.Stages[0])));
        Assert.HasCount(1, form.Variants.Rows);
    }

    /// <summary>AC-5, for both sides and both orders.</summary>
    [TestMethod]
    [DataRow(ActorSides.Hero, false)]
    [DataRow(ActorSides.Hero, true)]
    [DataRow(ActorSides.Enemy, false)]
    [DataRow(ActorSides.Enemy, true)]
    public async Task VariantWithAModelHasTheRadiusOfTheModel(string side, bool isRadiusFirst)
    {
        var isHero = side == ActorSides.Hero;
        var (brain, radius) = isHero
            ? (VaryingSettings.ActorBrain, VaryingSettings.VisionRadius)
            : (VaryingSettings.EnemyBrain, VaryingSettings.EnemyVisionRadius);
        form.SetEnemyValue(3);
        form.SetMode(isHero ? "Enemies" : "Hero");
        (form.VisionRadius, form.EnemyVisionRadius) = isHero ? (7, 5) : (5, 7);
        form.SetVariantCount(3);

        // Without a row for the radius.
        var brains = Add(brain);
        ChooseModels();
        AssertRadii(7, 3, 5);
        await form.StartAsync();
        Assert.AreEqual(7, GetCommon(sent[^1].Experiment));

        if (isRadiusFirst)
        {
            form.RemoveVarying(brains);
            form.AddVarying(radius);
            brains = Add(brain);
            ChooseModels();
        }
        else
        {
            form.AddVarying(radius);
        }

        var radii = form.Variants.Find(radius)!;
        form.SetNumber(radii, 0, 8);
        AssertRadii(8, 3, 5);
        Assert.AreSequenceEqual([false, true, true], Enumerable.Range(0, 3).Select(variant => form.IsRadiusOfModel(radii, variant)));
        await form.StartAsync();
        var settings = sent[^1].Experiment.Settings!;
        Assert.AreSequenceEqual([8, null, null], settings.Single(row => row!.Setting == radius)!.Numbers!);
        Assert.AreSequenceEqual(
            [("Random", null), ("TrainedModel", 3L), ("TrainedModel", 5L)],
            settings.Single(row => row!.Setting == brain)!.Brains!.Select(item => (item!.Brain!, item.ModelId)));
        Assert.IsNull(GetCommon(sent[^1].Experiment));

        // The value from before, not that of the model.
        form.Choose(brains, 1, new BrainChoice("Random"), models);
        AssertRadii(8, 7, 5);

        foreach (var variant in new[] { 0, 1 })
        {
            form.Choose(brains, variant, BrainChoice.Of(3), models);
        }

        AssertRemoved([radius], [brain]);
        Assert.DoesNotContain(radius, form.AvailableSettings);
        Assert.IsTrue(form.PlaysOnlyWithModels(side));
        await form.StartAsync();
        Assert.IsNull(GetCommon(sent[^1].Experiment));
        form.Choose(brains, 0, new BrainChoice("Random"), models);
        Assert.Contains(radius, form.AvailableSettings);

        void ChooseModels()
        {
            form.Choose(brains, 0, new BrainChoice("Random"), models);
            form.Choose(brains, 1, BrainChoice.Of(3), models);
            form.Choose(brains, 2, BrainChoice.Of(5), models);
        }

        void AssertRadii(params int?[] expected) => Assert.AreSequenceEqual(
            expected, form.Trainings.Select(training => isHero ? training.VisionRadius : training.EnemyVisionRadius));

        int? GetCommon(StartExperimentDto experiment) =>
            isHero ? experiment.Training!.VisionRadius : experiment.Training!.Enemies!.VisionRadius;
    }

    /// <summary>A common model has no common radius; once the brain varies, the one of the user counts for the simple brains.</summary>
    [TestMethod]
    public void CommonRadiusComesBackWhenTheBrainVaries()
    {
        form.SetEnemyValue(3);
        form.EnemyVisionRadius = 7;
        form.ChooseForEnemies(BrainChoice.Of(3), models);
        Assert.AreEqual((3, true), (form.EnemyVisionRadius, form.IsEnemyVisionRadiusFixed));
        Assert.DoesNotContain(VaryingSettings.EnemyVisionRadius, form.AvailableSettings);

        var row = Add(VaryingSettings.EnemyBrain);
        Assert.IsTrue(form.PlaysOnlyWithModels(ActorSides.Enemy));
        form.Choose(row, 1, new BrainChoice("Chaser"), models);
        Assert.AreEqual((7, false), (form.EnemyVisionRadius, form.IsEnemyVisionRadiusFixed));
        Assert.AreSequenceEqual([3, 7], form.Trainings.Select(training => training.EnemyVisionRadius));

        form.AddVarying(VaryingSettings.EnemyVisionRadius);
        form.RemoveVarying(row);
        AssertRemoved([VaryingSettings.EnemyVisionRadius], []);
        Assert.AreEqual(3, form.EnemyVisionRadius);
    }

    /// <summary>AC-6.</summary>
    [TestMethod]
    public void CalculatedValuesAreThoseOfEveryVariant()
    {
        var stage = form.Stages[0];
        form.Stages.ToList().ForEach(item => item.MaxTurns = 100);
        var speed = Add(VaryingSettings.ActorSpeed, 1, 2);
        var penalty = Add(VaryingSettings.Penalty, -1, -2);
        Assert.AreEqual(new ValueRange<decimal>(-0.01m, -0.01m), form.GetPenaltiesPerStep(stage, ActorSides.Hero));
        Assert.AreEqual("100 to 200", form.GetRange(item => item.GetLongestEpisode(stage, ActorSides.Hero))?.ToText(ShowNumber));

        form.WallPenalty = -0.005m;
        Assert.AreEqual("at worst -0.5 to -1 per episode", form.GetHighestWallCost(ActorSides.Hero));
        Assert.AreEqual(new ValueRange<decimal>(0, 0.5m), form.HalfwayRewards);

        stage.MaxTurns = 1_000;
        Assert.AreEqual("3000 to 6000", form.GetRange(item => item.GetStepsPerGame(stage))?.ToText(ShowNumber));
        Assert.AreEqual("2 to 5", form.GetRange(item => item.GetGames(stage))?.ToText(ShowNumber));

        // One that is not known makes the lowest and the highest unknown.
        form.SetNumber(speed, 1, null);
        Assert.IsNull(form.GetRange(item => item.GetGames(stage)));
        Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero));
        form.SetNumber(speed, 1, 2);
        form.SetNumber(penalty, 0, 1);
        Assert.IsNull(form.GetPenaltiesPerStep(stage, ActorSides.Hero));
        Assert.IsNull(form.HalfwayRewards);

        static string ShowNumber(int number) => $"{number}";
    }

    [TestMethod]
    public void HighestCostOfHitsKnowsAPriceOfZero()
    {
        form.Stages.ToList().ForEach(item => item.MaxTurns = 100);
        form.ActorSpeed = 1;
        var row = Add(VaryingSettings.WallPenalty, 0, -0.005m);
        Assert.AreEqual("at worst 0 to -0.5 per episode", form.GetHighestWallCost(ActorSides.Hero));
        form.SetNumber(row, 0, -0.005m);
        Assert.AreEqual("at worst -0.5 per episode (100 turns x speed 1)", form.GetHighestWallCost(ActorSides.Hero));
        form.SetNumber(row, 0, 0);
        form.SetNumber(row, 1, 0);
        Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero));
    }

    /// <summary>AC-6.</summary>
    [TestMethod]
    public void TypedNumbersMakeTheValueOfTheEnemiesUseless()
    {
        form.SetEnemyValue(3);
        form.SetEnemyWay(EnemyWay.FixedNumber);
        Add(VaryingSettings.EnemyValue, 3, 9);
        Assert.AreEqual(new ValueRange<int>(3, 9), form.GetRange(training => training.GetEnemyCount(form.Stages[1])));
        Assert.IsNull(form.RemarkOfTypedNumbers);

        form.Stages[1].TypedEnemyCount = 4;
        Assert.AreEqual(new ValueRange<int>(4, 4), form.GetRange(training => training.GetEnemyCount(form.Stages[1])));
        Assert.AreEqual("No effect in stage 2, where the number is typed.", form.RemarkOfTypedNumbers);
        Assert.IsNull(form.GetVariantsError());

        form.Stages[0].TypedEnemyCount = 4;
        Assert.AreEqual("No effect in stages 1 and 2, where the numbers are typed.", form.RemarkOfTypedNumbers);
        form.Stages[2].IsMarked = false;
        Assert.StartsWith("No effect: every stage with enemies has a typed number.", form.GetVariantsError());
        form.Stages[0].TypedEnemyCount = null;
        Assert.IsNull(form.GetVariantsError());
    }

    /// <summary>AC-6 and AC-1: a proposal is for variant 1, and one that was asked for before a change counts for nothing.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ProposalHasTheValuesOfTheFirstVariant(bool isSwitch)
    {
        form.SetEnemyValue(3);
        var row = Add(VaryingSettings.EnemyValue, 4, 9);
        List<ProposedStagesQueryDto> asked = [];
        var first = new TaskCompletionSource<IReadOnlyList<ProposedStageDto>>();
        var following = form.FollowSettingsAsync(ReadAsync);
        Assert.AreEqual(4, asked.Single().EnemyValue);

        if (isSwitch)
        {
            form.SetHasVariants(false);
        }
        else
        {
            form.SetNumber(row, 0, 5);
        }

        form.Stages[1].TypedEnemyCount = 2;
        first.SetResult([new(99, 99, 700, 5, true, 1)]);
        await following;
        Assert.HasCount(3, form.Stages);
        Assert.AreEqual(2, form.Stages[1].TypedEnemyCount);

        form.Stages[1].TypedEnemyCount = null;
        await form.FollowSettingsAsync(ReadAsync);
        Assert.AreEqual(isSwitch ? 3 : 5, asked[^1].EnemyValue);
        if (!isSwitch)
        {
            // Another variant changes no proposal.
            form.SetNumber(row, 1, 8);
            Assert.IsFalse(form.NeedsProposal);
        }

        Task<IReadOnlyList<ProposedStageDto>> ReadAsync(ProposedStagesQueryDto query)
        {
            asked.Add(query);
            return asked.Count == 1 ? first.Task : Task.FromResult(TestData.ProposedStages);
        }
    }

    /// <summary>AC-7: the steps of one actor and of all actors.</summary>
    [TestMethod]
    public void TurnsNameTheVariantsThatTheyAreWrongFor()
    {
        var stage = form.Stages[0];
        var speed = Add(VaryingSettings.ActorSpeed, 1, 3);
        Assert.AreEqual("Variant 2: Turns x speed must be at most 20,000.", form.GetTurnsError(stage, 10_000));
        Assert.IsNull(form.GetTurnsError(stage, 6_666));
        form.SetNumber(speed, 0, 3);
        Assert.AreEqual("Turns x speed must be at most 20,000.", form.GetTurnsError(stage, 10_000));

        form.RemoveVarying(speed);
        (stage.Width, stage.Height) = (150, 100);
        form.SetEnemyValue(5);
        form.SetEnemyWay(EnemyWay.FixedNumber);
        var enemies = Add(VaryingSettings.EnemyValue, 5, 50);
        Assert.AreEqual(
            "Variant 2: At most 970: all actors together can make 100,000 steps.", form.GetTurnsError(stage, 3_000));
        Assert.IsNull(form.GetTurnsError(stage, 970));
        form.SetVariantCount(4);
        form.SetNumber(enemies, 3, 50);
        Assert.StartsWith("Variants 2 and 4: At most 970", form.GetTurnsError(stage, 3_000));
    }

    /// <summary>AC-7: 10x10, distance 9 and the number 9 fit without blocks and not with 20% of them.</summary>
    [TestMethod]
    public void RoomIsThatOfEveryVariant()
    {
        form.SetEnemyValue(9);
        form.SetEnemyWay(EnemyWay.FixedNumber);
        form.EnemyDistance = 9;
        var blocks = Add(VaryingSettings.BlockSharePercent, 0, 20);
        Assert.AreEqual("at most 8 to 9", form.GetHintOfRoom(form.Stages[0]));
        Assert.StartsWith("Variant 2: Gives 9 enemies in stage 1 with 10x10, but at most 8 are possible.", form.GetEnemyValueError(9));

        // A typed number takes the place of the calculated one.
        form.Stages[0].TypedEnemyCount = 8;
        Assert.IsNull(form.GetEnemyValueError(9));
        form.Stages[0].TypedEnemyCount = 9;
        Assert.AreEqual("Variant 2: At most 8 are possible.", form.GetEnemyCountError(form.Stages[0], 9));
        form.SetNumber(blocks, 1, 0);
        Assert.IsNull(form.GetEnemyCountError(form.Stages[0], 9));

        var distance = Add(VaryingSettings.EnemyDistance, 9, 10);
        Assert.IsNull(form.GetNumberError(distance, 0, 9));
        Assert.StartsWith("Is 10, but must be smaller than the width of every stage with enemies, and stage 1 has 10:",
            form.GetNumberError(distance, 1, 10));
    }

    /// <summary>AC-8.</summary>
    [TestMethod]
    public void EqualValuesAreWarnings()
    {
        Assert.AreEqual("Add at least one setting that varies.", form.GetVariantsError());
        form.SetVariantCount(3);
        var reward = Add(VaryingSettings.ExitReward, 1, 1.00m, 1);
        Assert.IsNull(form.GetVariantsError());
        Assert.AreSequenceEqual(
            ["Plus: reward for the exit: the same value in every variant.", "Variants 1, 2 and 3 are equal."], form.GetVariantWarnings());

        form.SetNumber(reward, 2, 5);
        Assert.AreSequenceEqual(["Variants 1 and 2 are equal."], form.GetVariantWarnings());
        var speed = Add(VaryingSettings.ActorSpeed, 1, 2, 1);
        Assert.IsEmpty(form.GetVariantWarnings());
        form.SetNumber(speed, 1, null);
        Assert.IsEmpty(form.GetVariantWarnings());
    }

    /// <summary>AC-10.</summary>
    [TestMethod]
    public void SizeFollowsTheStagesAndTheNumber()
    {
        form.SetVariantCount(4);
        Assert.AreEqual(
            "4 trainings, at least 30,000 episodes each, 120,000 in all, or fewer when a training ends early.", form.SizeOfExperiment);
        form.Stages[0].Episodes = 500;
        form.Remove(form.Stages[2]);
        form.SetVariantCount(2);
        Assert.AreEqual(
            "2 trainings, at least 10,500 episodes each, 21,000 in all, or fewer when a training ends early.", form.SizeOfExperiment);
        form.SetMode("BothAtOnce");
        Assert.EndsWith("21,000 in all.", form.SizeOfExperiment);
        form.Stages[0].Episodes = null;
        Assert.IsNull(form.SizeOfExperiment);
    }

    /// <summary>AC-13: Host makes the same names, see ExperimentRulesTests.</summary>
    [TestMethod]
    [DynamicData(nameof(ExperimentNameCase.Keys), typeof(ExperimentNameCase))]
    public void NameIsThatOfHost(string key)
    {
        var item = ExperimentNameCase.Get(key);
        var training = item.Training;
        form.SetMode(training.Learns);
        form.SetEnemyWay(training.Way);
        form.SetEnemyValue(training.Enemies);
        (form.BlockSharePercent, form.VisionRadius, form.ActorSpeed) = (training.BlockSharePercent, training.HeroRadius, training.HeroSpeed);
        (form.EnemyVisionRadius, form.EnemySpeed) = (training.EnemyRadius, training.EnemySpeed);
        while (form.Stages.Count > training.Sizes.Count)
        {
            form.Remove(form.Stages[^1]);
        }

        foreach (var (stage, size, typed) in form.Stages.Zip(training.Sizes, training.TypedEnemies))
        {
            (stage.Width, stage.Height, stage.TypedEnemyCount) = (size.Width, size.Height, typed);
        }

        foreach (var setting in item.Varying.Split(' '))
        {
            form.AddVarying(setting);
        }

        Assert.AreEqual(item.Text, form.Name);
    }

    /// <summary>AC-13.</summary>
    [TestMethod]
    public void NameOfAnExperimentIsShorter()
    {
        Assert.IsNull(form.GetNameError(new string('a', 46)));
        Assert.StartsWith("Must be at most 46 ", form.GetNameError(new string('a', 47)));
        form.SetHasVariants(false);
        Assert.IsNull(form.GetNameError(new string('a', 50)));
    }

    /// <summary>AC-13: a taken name of a training is named too.</summary>
    [TestMethod]
    public async Task TakenNameStandsAtTheName()
    {
        api.StartExperiment = (_, _, _) => throw new ApiException(ErrorCodes.ExperimentNameTaken, 409)
        {
            TakenExperimentName = new TakenExperimentName("Exits v2", IsOfTraining: true),
        };
        form.Name = "Exits";
        await form.StartAsync();

        Assert.AreEqual("A training has the name Exits v2 already.", form.GetNameError("Exits"));
        Assert.IsNull(form.GetNameError("Other"));
    }

    [TestMethod]
    public async Task ExperimentIsSentAsItStandsInTheForm()
    {
        form.SetEnemyValue(3);
        form.SetMode("BothInTurns");
        form.Seed = 9;
        form.Name = "Exits";
        Add(VaryingSettings.EnemyValue, 1.5m, 9);
        Add(VaryingSettings.EnemyWallPenalty, 0, -0.005m);
        Add(VaryingSettings.ActorSpeed, 1, 2);
        form.Name = "Exits";

        Assert.AreEqual(new StartedRun(7, "Exits", 2), await form.StartAsync());

        var (experiment, _) = sent.Single();
        Assert.AreEqual(("Exits", 2), (experiment.Name, experiment.Variants));
        Assert.AreEqual(
            new StartTrainingDto
            {
                Learns = "BothInTurns",
                LearningsPerPhase = 3,
                BlockSharePercent = 20,
                VisionRadius = 5,
                Enemies = new EnemySettingsDto { Way = "Per10x10BySide", Distance = 5, Speed = 2, VisionRadius = 5 },
                ExitReward = 1,
                CaughtPenalty = -1,
                Penalty = -1,
                WallPenalty = 0,
                EnemyRewards = new EnemyRewardsDto { CatchReward = 1, CatchBonus = 0.2m, ExitPenalty = -1, Penalty = -1 },
                Seed = 9,
            },
            experiment.Training! with { Stages = null });
        Assert.HasCount(3, experiment.Training.Stages!);
        Assert.AreSequenceEqual(
            ["EnemyValue: 1.5 9", "EnemyWallPenalty: 0 -0.005", "ActorSpeed: 1 2"],
            experiment.Settings!.Select(row => FormattableString.Invariant($"{row!.Setting}: {row.Numbers![0]} {row.Numbers[1]}")));
        Assert.IsTrue(experiment.Settings!.All(row => row!.Brains is null));
    }

    /// <summary>AC-7: errors of Host and of Simulation by their paths.</summary>
    [TestMethod]
    public async Task RefusalsStandWhereTheyBelong()
    {
        form.SetEnemyValue(3);
        var brains = Add(VaryingSettings.EnemyBrain);
        var enemies = Add(VaryingSettings.EnemyValue, 3, 9);
        var blocks = Add(VaryingSettings.BlockSharePercent, 20, 30);
        form.Stages[1].TypedEnemyCount = 2;
        api.StartExperiment = (_, _, _) => throw new ApiException(
            ErrorCodes.InvalidEpisodeSetup,
            400,
            fieldErrors: new Dictionary<string, IReadOnlyList<string>>
            {
                ["settings[0].brains[1]"] = ["No such model."],
                ["settings[1].numbers[1]"] = ["Variant 2: too many."],
                ["training.stages[0].maxTurns"] = ["Variant 2: too long."],
                ["training.stages[1].enemyCount"] = ["Variant 1: no room."],
                ["training.stages[0].enemyCount"] = ["Not typed."],
                ["training.exitReward"] = ["Too small."],
                ["training.blockSharePercent"] = ["Must be omitted, because it varies."],
                ["training.stages"] = ["Too few."],
                ["training.seed"] = ["Not this."],
                ["settings[2].setting"] = ["Is already in another row."],
                ["settings"] = ["Too many rows."],
                ["variants"] = ["Too many variants."],
                ["name"] = ["Not this name."],
            });
        Assert.IsNull(await form.StartAsync());

        Assert.StartsWith("No such model.", form.GetBrainError(brains, 1, brains.Cells[1].Brain, models));
        Assert.IsNull(form.GetBrainError(brains, 0, brains.Cells[0].Brain, models));
        Assert.AreEqual("Variant 2: too many.", form.GetNumberError(enemies, 1, 9));
        Assert.IsNull(form.GetNumberError(enemies, 1, 8));
        Assert.IsNull(form.GetNumberError(enemies, 0, 3));
        Assert.AreEqual("Variant 2: too long.", form.GetTurnsError(form.Stages[0], 200));
        Assert.AreEqual("Variant 1: no room.", form.GetEnemyCountError(form.Stages[1], 2));
        Assert.AreEqual("Too small.", form.GetExitRewardError(1));
        Assert.IsNull(form.HalfwayRewards);
        Assert.AreEqual("Too many variants.", form.GetCountRefusal(2));
        Assert.AreEqual("Not this name.", form.GetNameError(form.Name));
        Assert.AreSequenceEqual(
            [
                "Block share, %: Is already in another row.", "blockSharePercent: Must be omitted, because it varies.",
                "seed: Not this.", "settings: Too many rows.", "stages: Too few.", "stages[0].enemyCount: Not typed.",
            ],
            form.UnplacedErrors.Order(StringComparer.OrdinalIgnoreCase));

        // The number of the enemies was refused for these maps, and the error goes with its row.
        form.SetNumber(blocks, 1, 20);
        Assert.IsNull(form.GetNumberError(enemies, 1, 9));
        form.SetNumber(blocks, 1, 30);
        form.RemoveVarying(brains);
        Assert.AreEqual("Variant 2: too many.", form.GetNumberError(enemies, 1, 9));

        form.SetHasVariants(false);
        Assert.IsNull(form.Failure);
        Assert.IsEmpty(form.UnplacedErrors);
    }

    /// <summary>A refused reward of a cell is as wrong as one outside its limits.</summary>
    [TestMethod]
    public async Task NothingIsCalculatedFromARefusedCell()
    {
        var row = Add(VaryingSettings.Penalty, -1, -2);
        api.StartExperiment = (_, _, _) => throw TestData.Refused("settings[0].numbers[1]", "No.");
        await form.StartAsync();
        Assert.IsNull(form.HalfwayRewards);
        Assert.IsNull(form.GetPenaltiesPerStep(form.Stages[0], ActorSides.Hero));
        form.SetNumber(row, 1, -3);
        Assert.IsNotNull(form.HalfwayRewards);
    }

    /// <summary>AC-12, with the form alone: a lost answer, 503, then success.</summary>
    [TestMethod]
    public async Task UnknownResultLocksEverythingAndTryAgainSendsTheSame()
    {
        var failures = new Queue<Exception>([TestData.Lost(), TestData.Refused("name", "No.")]);
        api.StartExperiment = (experiment, key, _) =>
        {
            sent.Add((experiment, key));
            throw failures.Count > 0 ? failures.Dequeue() : new InvalidOperationException();
        };
        var clock = new FakeTimeProvider(TestData.Now) { AutoAdvanceAmount = TimeSpan.Zero };
        var locked = new TrainingForm(TestData.Options, TestData.ProposedStages, new CommandSender(api, clock));
        locked.SetHasVariants(true);
        locked.AddVarying(VaryingSettings.ExitReward);
        var row = locked.Variants.Rows.Single();
        var starting = locked.StartAsync();
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.IsNull(await starting);

        Assert.IsTrue(locked.IsNotConfirmed && locked.AreSettingsLocked && locked.IsLocked);
        locked.SetHasVariants(false);
        locked.AddVarying(VaryingSettings.Penalty);
        locked.RemoveVarying(row);
        Assert.IsTrue(locked.Variants.IsOn);
        Assert.AreSequenceEqual([row], locked.Variants.Rows);

        api.StartExperiment = (experiment, key, _) =>
        {
            sent.Add((experiment, key));
            return Task.FromResult(new ExperimentStartedDto(7, "Exits", 5));
        };
        Assert.AreEqual(7, (await locked.TryAgainAsync())!.Id);
        Assert.HasCount(3, sent);
        Assert.HasCount(1, sent.Select(start => start.Key).Distinct().ToList());
        Assert.IsTrue(sent.All(start => ReferenceEquals(start.Experiment, sent[0].Experiment)));

        await locked.StartAsync();
        Assert.AreNotEqual(sent[0].Key, sent[^1].Key);
    }

    private VaryingRow Add(string setting, params decimal?[] numbers)
    {
        form.AddVarying(setting);
        var row = form.Variants.Find(setting)!;
        foreach (var (variant, number) in numbers.Index())
        {
            form.SetNumber(row, variant, number);
        }

        return row;
    }

    private void AssertRemoved(string[] removed, string[] left)
    {
        Assert.AreSequenceEqual(removed, form.Variants.Removed);
        Assert.AreSequenceEqual(left, form.Variants.Rows.Select(row => row.Setting));
    }
}
