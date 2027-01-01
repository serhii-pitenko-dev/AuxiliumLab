using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>
/// How the settings, the stages and the refusals of Host work together in the form of one training. Written before the rules were
/// taken out of the form (spec 0022, T-8), so they say what it did then.
/// </summary>
[TestClass]
public sealed class TrainingFormRulesTests
{
    private readonly FakeApi api = new();
    private readonly ModelList models = new();
    private readonly TrainingForm form;

    /// <summary>10x10, 20x20 and 30x30 without enemies.</summary>
    public TrainingFormRulesTests()
    {
        form = CreateForm();
        models.Show([TestData.Model, TestData.EnemyModel]);
    }

    /// <summary>A refused value is as wrong as one outside of its limits, so nothing is calculated from it.</summary>
    [TestMethod]
    [DataRow("exitReward", false, true, true, true, true)]
    [DataRow("penalty", false, false, true, true, true)]
    [DataRow("wallPenalty", true, true, false, true, true)]
    [DataRow("enemyRewards.catchReward", true, true, true, false, true)]
    [DataRow("enemyRewards.penalty", true, true, true, false, false)]
    [DataRow("caughtPenalty", true, true, true, true, true)]
    public async Task NothingIsCalculatedFromARefusedReward(
        string field, bool halfway, bool perStep, bool cost, bool halfwayCatch, bool perStepOfEnemy)
    {
        form.SetMode("BothAtOnce");
        (form.WallPenalty, form.EnemyWallPenalty) = (-0.01m, -0.01m);
        AssertCalculated(true, true, true, true, true);

        await RefuseAsync(field);
        AssertCalculated(halfway, perStep, cost, halfwayCatch, perStepOfEnemy);

        (form.ExitReward, form.Penalty, form.WallPenalty) = (2, -2, -0.02m);
        (form.CatchReward, form.EnemyPenalty) = (2, -2);
        AssertCalculated(true, true, true, true, true);

        void AssertCalculated(params bool[] expected) => Assert.AreSequenceEqual(
            expected,
            [
                form.HalfwayReward is not null,
                form.Stages[0].GetPenaltyPerStep(ActorSides.Hero) is not null,
                form.GetHighestWallCost(ActorSides.Hero) is not null,
                form.HalfwayCatchReward is not null,
                form.Stages[0].GetPenaltyPerStep(ActorSides.Enemy) is not null,
            ]);
    }

    [TestMethod]
    public async Task PriceOfAnEnemyThatWasRefusedHasNoHighestCost()
    {
        form.SetMode("Enemies");
        form.EnemyWallPenalty = -0.01m;
        Assert.IsNotNull(form.GetHighestWallCost(ActorSides.Enemy));

        await RefuseAsync("enemyRewards.wallPenalty");

        Assert.IsNull(form.GetHighestWallCost(ActorSides.Enemy));
        Assert.AreEqual("Not this one.", form.GetEnemyWallPenaltyError(-0.01m));
        Assert.AreEqual("Must be -1 to 0.", form.GetEnemyWallPenaltyError(-2));
    }

    /// <summary>What the form finds out itself is said first, and a refusal holds only for the maps it was given for.</summary>
    [TestMethod]
    public async Task RefusedNumberOfEnemiesHoldsForItsMaps()
    {
        form.SetEnemyValue(3);
        await RefuseAsync("enemies.value");
        Assert.AreEqual("Not this one.", form.GetEnemyValueError(3));
        Assert.AreEqual("Must be 0 to 50.", form.GetEnemyValueError(51));

        foreach (var (change, back) in new (Action, Action)[]
        {
            (() => form.BlockSharePercent = 21, () => form.BlockSharePercent = 20),
            (() => form.EnemyDistance = 4, () => form.EnemyDistance = 5),
            (() => form.Stages[2].Width = 31, () => form.Stages[2].Width = 30),
            (() => form.Stages[0].IsMarked = false, () => form.Stages[0].IsMarked = true),
            (() => form.Stages[1].TypedEnemyCount = 6, () => form.Stages[1].TypedEnemyCount = null),
        })
        {
            change();
            Assert.IsNull(form.GetEnemyValueError(3));
            back();
            Assert.AreEqual("Not this one.", form.GetEnemyValueError(3));
        }
    }

    /// <summary>An empty value is neither a number nor none.</summary>
    [TestMethod]
    public void NumbersAreUnknownWithoutAValidValue()
    {
        form.SetEnemyValue(3);
        form.Stages[1].TypedEnemyCount = 6;

        // Typed numbers do not depend on a wrong value, and the turns are then limited only where the number is known.
        form.ActorSpeed = 1;
        form.SetEnemyValue(1.234m);
        AssertCounts(null, 6, null);
        Assert.IsNull(form.GetTurnsError(form.Stages[2], 7_693));
        Assert.IsNull(form.GetTurnsError(form.Stages[1], 7_692));
        Assert.StartsWith("At most 7,692: ", form.GetTurnsError(form.Stages[1], 7_693));

        form.SetEnemyValue(null);
        AssertCounts(null, null, null);
        Assert.IsFalse(form.HasEnemies || form.HasMarks || form.Stages.Any(stage => stage.WithEnemies));
        Assert.AreEqual(55, form.ThresholdPercent);

        form.SetEnemyValue(0);
        AssertCounts(0, 0, 0);

        void AssertCounts(params int?[] expected) => Assert.AreSequenceEqual(expected, form.Stages.Select(stage => stage.EnemyCount));
    }

    /// <summary>A side that learns has its own limit of steps; all actors count together whoever learns.</summary>
    [TestMethod]
    [DataRow("Hero", 1, 10, 9_091, "At most 9,090: all actors together can make 100,000 steps.")]
    [DataRow("Hero", 1, 10, 9_090, null)]
    [DataRow("Hero", 10, 1, 2_001, "Turns x speed must be at most 20,000.")]
    [DataRow("Enemies", 10, 1, 9_091, "At most 9,090: all actors together can make 100,000 steps.")]
    [DataRow("Enemies", 10, 1, 9_090, null)]
    [DataRow("Enemies", 1, 10, 2_001, "Turns x speed must be at most 20,000.")]
    [DataRow("BothAtOnce", 1, 10, 2_001, "Turns x speed must be at most 20,000.")]
    [DataRow("BothAtOnce", 10, 1, 2_001, "Turns x speed must be at most 20,000.")]
    [DataRow("BothAtOnce", 10, 1, 2_000, null)]
    public void TurnsAreLimitedForEverySideThatLearns(string learns, int hero, int enemy, int turns, string? error)
    {
        form.SetEnemyWay(EnemyWay.FixedNumber);
        form.SetEnemyValue(1);
        form.SetMode(learns);
        (form.ActorSpeed, form.EnemySpeed) = (hero, enemy);

        Assert.AreEqual(error, form.GetTurnsError(form.Stages[0], turns));
    }

    [TestMethod]
    public void StageHasTheValuesOfItsSide()
    {
        form.SetMode("BothAtOnce");
        (form.ActorSpeed, form.EnemySpeed, form.Penalty, form.EnemyPenalty) = (1, 2, -1, -4);
        var stage = form.Stages[0];
        stage.MaxTurns = 100;

        Assert.AreEqual((100, 200), (stage.GetLongestEpisode(ActorSides.Hero), stage.GetLongestEpisode(ActorSides.Enemy)));
        Assert.AreEqual(
            (-0.01m, -0.02m), (stage.GetPenaltyPerStep(ActorSides.Hero), stage.GetPenaltyPerStep(ActorSides.Enemy)));
        Assert.AreEqual((null, 8), (stage.StepsPerGame, stage.Games));

        // With enemies the number of games does not depend on the turns.
        stage.MaxTurns = null;
        Assert.AreEqual((null, 8), (stage.GetLongestEpisode(ActorSides.Hero), stage.Games));
    }

    /// <summary>The narrowest stage with enemies decides, the first of equal ones. A width that is not valid says nothing.</summary>
    [TestMethod]
    public void DistanceIsComparedWithTheNarrowestStageWithEnemies()
    {
        form.SetEnemyValue(1);
        (form.Stages[1].Width, form.Stages[2].Width) = (8, 8);
        Assert.IsNull(form.GetEnemyDistanceError(7));
        AssertStage(2, 8);
        form.Stages[1].Width = 1;
        AssertStage(3, 8);
        form.Stages[2].IsMarked = false;
        Assert.IsNull(form.GetEnemyDistanceError(8));
        AssertStage(1, 10, distance: 10);

        void AssertStage(int number, int width, int distance = 8) => Assert.StartsWith(
            $"Is {distance}, but must be smaller than the width of every stage with enemies, and stage {number} has {width}: ",
            form.GetEnemyDistanceError(distance));
    }

    /// <summary>The stage with the least room decides, the first of equal ones, and a distance that is too large comes first.</summary>
    [TestMethod]
    public void ValueIsComparedWithTheStageWithTheLeastRoom()
    {
        form.SetEnemyWay(EnemyWay.FixedNumber);
        form.SetEnemyValue(50);
        AssertStage(1);
        form.AddBelow(form.Stages[0]);
        AssertStage(1);
        form.Stages[0].TypedEnemyCount = 1;
        AssertStage(2);

        form.EnemyDistance = 10;
        Assert.IsNull(form.GetEnemyValueError(50));
        form.EnemyDistance = 5;
        form.Stages[1].Height = null;
        Assert.IsNull(form.GetEnemyValueError(50), "20x20 has room for 50.");

        void AssertStage(int number) => Assert.AreEqual(
            $"Gives 50 enemies in stage {number} with 10x10, but at most 44 are possible. The largest value there is 44.",
            form.GetEnemyValueError(50));
    }

    /// <summary>Everything that the stages depend on, and only with enemies.</summary>
    [TestMethod]
    public async Task ProposalFollowsEverySettingItDependsOn()
    {
        List<ProposedStagesQueryDto> asked = [];
        form.ActorSpeed = 4;
        Assert.IsFalse(form.NeedsProposal);
        (form.EnemySpeed, form.EnemyDistance) = (null, null);
        Assert.IsTrue(form.CanPropose, "Without enemies their fields do not count.");
        (form.EnemySpeed, form.EnemyDistance) = (2, 5);

        Action[] changes =
        [
            () => form.SetEnemyValue(2), () => form.EnemySpeed = 3, () => form.EnemyDistance = 6, () => form.BlockSharePercent = 25,
            () => form.ActorSpeed = 5, () => form.SetMode("BothInTurns"), () => form.SetEnemyWay(EnemyWay.FixedNumber),
        ];
        foreach (var (index, change) in changes.Index())
        {
            change();
            Assert.IsTrue(form.NeedsProposal, $"Change {index}");
            await form.FollowSettingsAsync(ReadAsync);
            Assert.IsFalse(form.NeedsProposal, $"Change {index}");
        }

        foreach (var change in new Action[]
        {
            () => form.VisionRadius = 6, () => form.EnemyVisionRadius = 6, () => form.LearningsPerPhase = 4, () => form.ExitReward = 2,
            () => form.EnemyPenalty = -2, () => form.Seed = 1, () => form.ProposalWidth = 40,
        })
        {
            change();
            Assert.IsFalse(form.NeedsProposal);
        }

        Assert.HasCount(changes.Length, asked);
        Assert.AreEqual(
            new ProposedStagesQueryDto
            {
                Width = 30, Height = 30, ActorSpeed = 4, Learns = "Hero", EnemyWay = "Per10x10BySide", EnemyValue = 2, EnemySpeed = 2,
                EnemyDistance = 5, BlockSharePercent = 20,
            },
            asked[0]);
        Assert.AreEqual(
            new ProposedStagesQueryDto
            {
                Width = 30, Height = 30, ActorSpeed = 5, Learns = "BothInTurns", EnemyCount = 2, EnemySpeed = 3, EnemyDistance = 6,
                BlockSharePercent = 25,
            },
            asked[^1]);

        foreach (var change in new Action[] { () => form.EnemySpeed = 11, () => form.EnemyDistance = null })
        {
            change();
            Assert.IsFalse(form.CanPropose || form.NeedsProposal);
            (form.EnemySpeed, form.EnemyDistance) = (3, 6);
        }

        Task<IReadOnlyList<ProposedStageDto>> ReadAsync(ProposedStagesQueryDto query)
        {
            asked.Add(query);
            return Task.FromResult(TestData.ProposedStages);
        }
    }

    [TestMethod]
    public async Task RemarkOfARefusedProposalGoesWithTheNextSettingAndComesBackWithIt()
    {
        form.SetEnemyValue(2);
        await form.FollowSettingsAsync(_ => throw TestData.Refused("enemyValue", "Too many."));
        Assert.AreEqual("No stages for 30x30 were proposed: Too many.", form.ProposalRemark);
        Assert.IsFalse(form.NeedsProposal);

        form.EnemyDistance = 6;
        Assert.IsNull(form.ProposalRemark);
        form.EnemyDistance = 5;
        form.VisionRadius = 6;
        Assert.IsNotNull(form.ProposalRemark);
    }

    /// <summary>A side that learns has other limits than one that only plays.</summary>
    [TestMethod]
    [DataRow("Hero", 10, 100)]
    [DataRow("Enemies", 100, 10)]
    [DataRow("BothInTurns", 10, 10)]
    public void LimitsOfTheRadiusFollowWhoLearns(string learns, int hero, int enemies)
    {
        form.SetMode(learns);

        Assert.AreEqual((hero, enemies), (form.VisionRadiusLimits.Max, form.EnemyVisionRadiusLimits.Max));
    }

    /// <summary>The two sides do not share anything, and a model that is not known (yet) takes the radius that stands there.</summary>
    [TestMethod]
    public void RadiusOfEverySideIsItsOwn()
    {
        form.SetEnemyValue(1);
        (form.VisionRadius, form.EnemyVisionRadius) = (4, 6);
        form.ChooseForEnemies(BrainChoice.Of(99), models);
        Assert.AreEqual((4, 6, false, true), GetRadii());
        form.ChooseForEnemies(BrainChoice.Of(3), models);
        Assert.AreEqual((4, 9, false, true), GetRadii());

        form.SetMode("Enemies");
        Assert.AreEqual((4, 6, false, false), GetRadii());
        form.Choose(BrainChoice.Of(3), models);
        Assert.AreEqual((7, 6, true, false), GetRadii());

        // As today: with another brain the radius of the model stays, not the one from before.
        form.Choose(new BrainChoice("Random"), models);
        Assert.AreEqual((7, 6, false, false), GetRadii());
        form.SetMode("Hero");
        Assert.AreEqual((7, 9, false, true), GetRadii());

        (int?, int?, bool, bool) GetRadii() =>
            (form.VisionRadius, form.EnemyVisionRadius, form.IsVisionRadiusFixed, form.IsEnemyVisionRadiusFixed);
    }

    /// <summary><em>Start similar</em>: what the training does not have keeps its default, for when the mode is changed.</summary>
    [TestMethod]
    public void CopyOfATrainingAgainstAModelHasDefaultsForTheRest()
    {
        var copy = CreateForm();
        var remarks = copy.FillWith(TestData.CreateTraining(
            5, TrainingStates.Completed, TestData.CreateStage(1) with { WithEnemies = true, EnemyCount = 2 }) with
        {
            Learns = "Enemies",
            Brain = Brains.TrainedModel,
            ModelId = 3,
            VisionRadius = 7,
            Enemies = TestData.NoEnemies with { Count = 2, Brain = null, VisionRadius = 8 },
            ExitReward = null,
            Penalty = null,
            WallPenalty = null,
            EnemyRewards = TestData.EnemyRewards with { CatchReward = 3 },
            ThresholdPercent = 41,
        });

        Assert.IsEmpty(remarks);
        Assert.AreEqual((7, true, 8, false), (
            copy.VisionRadius, copy.IsVisionRadiusFixed, copy.EnemyVisionRadius, copy.IsEnemyVisionRadiusFixed));
        Assert.AreEqual((3m, 41), (copy.CatchReward, copy.ThresholdPercent));

        copy.SetMode("Hero");
        Assert.AreEqual((5, false, 8, false), (
            copy.VisionRadius, copy.IsVisionRadiusFixed, copy.EnemyVisionRadius, copy.IsEnemyVisionRadiusFixed));
        Assert.AreEqual((1m, -1m, -1m, 0m, 41), (
            copy.ExitReward, copy.CaughtPenalty, copy.Penalty, copy.WallPenalty, copy.ThresholdPercent));
        Assert.AreEqual(new BrainChoice("Chaser"), copy.EnemyBrain);
    }

    /// <summary>An equal number with other decimals is no change, and an emptied threshold stays empty.</summary>
    [TestMethod]
    public void EqualValueIsNoChange()
    {
        form.Name = "Mine";
        form.ExitReward = 1.00m;
        form.ThresholdPercent = 55;
        Assert.AreEqual("Mine", form.Name);

        form.ThresholdPercent = null;
        Assert.IsTrue(form.HasNameOfHost);
        form.SetEnemyValue(1);
        Assert.IsNull(form.ThresholdPercent);
    }

    private TrainingForm CreateForm() =>
        new(TestData.Options, TestData.ProposedStages, new CommandSender(api, new FakeTimeProvider(TestData.Now)));

    private async Task RefuseAsync(string field)
    {
        api.StartTraining = (_, _, _) => throw TestData.Refused(field, "Not this one.");
        await form.StartAsync();
    }
}
