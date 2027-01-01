using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>What the form of a training calculates (spec 0013, requirements 4, 5 and 19).</summary>
[TestClass]
public sealed class TrainingFormTests
{
    private readonly FakeApi api = new();
    private readonly TrainingForm form;

    public TrainingFormTests() => form = new TrainingForm(
        TestData.Options,
        TestData.ProposedStages,
        new CommandSender(api, new FakeTimeProvider(TestData.Now)));

    [TestMethod]
    [DataRow(10, 600, 2_048, 8)]
    [DataRow(20, 1_200, 3_600, 4)]
    [DataRow(30, 1_800, 5_400, 3)]
    [DataRow(50, 3_000, 9_000, 1)]
    [DataRow(100, 6_000, 18_000, 1)]
    public void StageHasTheValuesOfTheSpec(int side, int longest, int stepsPerGame, int games)
    {
        var stage = form.Stages[0];
        stage.MaxTurns = 20 * side;

        Assert.AreEqual((longest, stepsPerGame, games), (stage.GetLongestEpisode(ActorSides.Hero), stage.StepsPerGame, stage.Games));
    }

    [TestMethod]
    [DataRow(100, 1, 2_048, 8)]
    [DataRow(682, 1, 2_048, 8)]
    [DataRow(683, 1, 2_049, 7)]
    [DataRow(2_730, 1, 8_190, 2)]
    [DataRow(2_731, 1, 8_193, 1)]
    [DataRow(10_000, 2, 60_000, 1)]
    public void RolloutChangesAtItsBorders(int turns, int speed, int stepsPerGame, int games)
    {
        form.ActorSpeed = speed;
        var stage = form.Stages[0];
        stage.MaxTurns = turns;

        Assert.AreEqual((stepsPerGame, games), (stage.StepsPerGame, stage.Games));
    }

    [TestMethod]
    [DataRow(null, 3)]
    [DataRow(200, null)]
    [DataRow(10_000, 3)]
    [DataRow(0, 3)]
    public void NothingIsCalculatedFromAWrongValue(int? turns, int? speed)
    {
        form.ActorSpeed = speed;
        var stage = form.Stages[0];
        stage.MaxTurns = turns;

        Assert.IsNull(stage.GetLongestEpisode(ActorSides.Hero));
        Assert.IsNull(stage.GetPenaltyPerStep(ActorSides.Hero));
        Assert.IsNull(stage.StepsPerGame);
        Assert.IsNull(stage.Games);
    }

    [TestMethod]
    public void RewardsFollowTheirFields()
    {
        Assert.AreEqual(0.5m, form.HalfwayReward);
        Assert.AreEqual(-1m / 600, form.Stages[0].GetPenaltyPerStep(ActorSides.Hero));

        form.ExitReward = 5;
        form.Penalty = -3;

        Assert.AreEqual(3.5m, form.HalfwayReward);
        Assert.AreEqual(-3m / 600, form.Stages[0].GetPenaltyPerStep(ActorSides.Hero));
    }

    /// <summary>Spec 0023, AC-20: price x turns x speed of the side, for the stage with the most turns.</summary>
    [TestMethod]
    public void HighestCostOfHitsFollowsEverythingItDependsOn()
    {
        Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero));

        form.WallPenalty = -0.005m;
        form.Stages[1].MaxTurns = 1000;
        Assert.AreEqual("at worst -15 per episode (1,000 turns x speed 3)", form.GetHighestWallCost(ActorSides.Hero));
        form.ActorSpeed = 2;
        Assert.AreEqual("at worst -10 per episode (1,000 turns x speed 2)", form.GetHighestWallCost(ActorSides.Hero));
        form.WallPenalty = -0.0001m;
        form.Stages[1].MaxTurns = 1001;
        Assert.AreEqual("at worst -0.2002 per episode (1,001 turns x speed 2)", form.GetHighestWallCost(ActorSides.Hero));
        form.Remove(form.Stages[1]);
        Assert.AreEqual("at worst -0.12 per episode (600 turns x speed 2)", form.GetHighestWallCost(ActorSides.Hero));

        foreach (var price in new decimal?[] { 0, null, 0.1m, -1.0001m, -0.00001m })
        {
            form.WallPenalty = price;
            Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero), $"{price}");
        }

        form.WallPenalty = -1;
        form.ActorSpeed = null;
        Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero));
        form.ActorSpeed = 1;
        form.Stages[0].MaxTurns = 0;
        Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero));
    }

    [TestMethod]
    public void HighestCostOfAnEnemyHasItsOwnPriceAndSpeed()
    {
        form.SetEnemyValue(1);
        form.SetMode("BothAtOnce");
        form.EnemyWallPenalty = -0.5m;
        form.EnemySpeed = 2;
        foreach (var stage in form.Stages)
        {
            stage.MaxTurns = 10;
        }

        form.Stages[0].MaxTurns = 20;
        Assert.AreEqual("at worst -20 per episode (20 turns x speed 2)", form.GetHighestWallCost(ActorSides.Enemy));
        Assert.IsNull(form.GetHighestWallCost(ActorSides.Hero), "Its price is 0.");
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("", null)]
    [DataRow("My model", null)]
    [DataRow(" My model", "Must be at most 50")]
    [DataRow("123456789012345678901234567890123456789012345678901", "Must be at most 50")]
    public void NameIsChecked(string? name, string? error)
    {
        if (error is null)
        {
            Assert.IsNull(form.GetNameError(name));
        }
        else
        {
            Assert.StartsWith(error, form.GetNameError(name));
        }
    }

    /// <summary>AC-9 of spec 0021. Every setting that the form has, each after a typed name.</summary>
    [TestMethod]
    public void EveryChangeOfASettingReplacesATypedName()
    {
        form.SetEnemyValue(2);
        var models = new ModelList();
        Action[] changes =
        [
            () => form.BlockSharePercent = 7, () => form.ActorSpeed = 4, () => form.VisionRadius = 6, () => form.Seed = 9,
            () => form.EnemyDistance = 4, () => form.EnemySpeed = 5, () => form.EnemyVisionRadius = 7,
            () => form.ChooseForEnemies(new BrainChoice("Random"), models), () => form.ExitReward = 2, () => form.CaughtPenalty = -2,
            () => form.Penalty = -3, () => form.ThresholdPercent = 31, () => form.SetEnemyValue(3), () => form.Stages[0].Width = 11,
            () => form.Stages[0].Height = 12, () => form.Stages[0].Episodes = 101, () => form.Stages[0].MaxTurns = 13,
            () => form.Stages[0].IsMarked = false, () => form.AddBelow(form.Stages[0]), () => form.Remove(form.Stages[0]),
            () => form.SetMode("BothInTurns"), () => form.LearningsPerPhase = 8, () => form.CatchReward = 3, () => form.CatchBonus = 4,
            () => form.ExitPenalty = -5, () => form.EnemyPenalty = -6, () => form.SetMode("Enemies"),
            () => form.Choose(new BrainChoice("Random"), models), () => form.SetEnemyWay(EnemyWay.PercentOfCells),
            () => form.EnemyWallPenalty = -0.5m, () => form.SetMode("Hero"), () => form.WallPenalty = -0.25m,
        ];
        foreach (var (index, change) in changes.Index())
        {
            form.Name = "Mine";
            change();
            Assert.AreEqual((true, form.NameOfHost), (form.HasNameOfHost, form.Name), $"Change {index}");

            // The same value again is no change.
            form.Name = "Mine";
            if (index is not (18 or 19))
            {
                change();
                Assert.AreEqual("Mine", form.Name, $"Change {index}");
            }
        }
    }

    [TestMethod]
    public void NameIsTypedOrKeptWhateverItsTextIs()
    {
        form.Name = form.NameOfHost;
        Assert.IsFalse(form.HasNameOfHost);
        form.VisionRadius = 7;
        Assert.AreEqual((true, "PPO 30x30 b20 r7 s3"), (form.HasNameOfHost, form.Name));

        form.KeepsName = true;
        form.VisionRadius = 8;
        Assert.AreEqual((false, "PPO 30x30 b20 r7 s3"), (form.HasNameOfHost, form.Name));
        form.Name = "";
        Assert.IsNotNull(form.GetNameError(form.Name));

        form.KeepsName = false;
        Assert.AreEqual((true, "PPO 30x30 b20 r8 s3"), (form.HasNameOfHost, form.Name));
        Assert.IsNull(form.GetNameError(form.Name));
    }

    /// <summary>The user goes on to the name while the stages still follow the last setting.</summary>
    [TestMethod]
    [DataRow(true, "Mine")]
    [DataRow(false, "PPO hero 50x10 b20 r5 s3 e2s")]
    public async Task OnlyAProposalThatTheUserAsksForReplacesATypedName(bool isFollowing, string expected)
    {
        IReadOnlyList<ProposedStageDto> answer = [new(50, 10, 700, 5, true, 1)];
        form.SetEnemyValue(2);

        await (isFollowing ? form.FollowSettingsAsync(ReadAsync) : form.ProposeAsync(ReadAsync));

        Assert.AreEqual(50, form.Stages.Single().Width);
        Assert.AreEqual(expected, form.Name);

        Task<IReadOnlyList<ProposedStageDto>> ReadAsync(ProposedStagesQueryDto query)
        {
            form.Name = "Mine";
            return Task.FromResult(answer);
        }
    }

    /// <summary>AC-14 of spec 0021.</summary>
    [TestMethod]
    public void ThresholdFollowsTheSettingsUntilOneIsTyped()
    {
        Assert.AreEqual(55, form.ThresholdPercent);
        form.SetEnemyValue(1);
        Assert.AreEqual((30, 80), (form.ThresholdPercent, form.ThresholdWithoutEnemies));
        form.SetEnemyValue(0);
        Assert.AreEqual((55, null), (form.ThresholdPercent, form.ThresholdWithoutEnemies));

        // The number that stands there already.
        form.Name = "Mine";
        form.KeepThreshold();
        Assert.AreEqual("Mine", form.Name);
        form.SetEnemyValue(1);
        Assert.AreEqual(55, form.ThresholdPercent);
    }

    /// <summary>AC-10 of spec 0010.</summary>
    [TestMethod]
    public void EpisodesPerStageGoIntoAllStagesOnce()
    {
        form.Stages[0].Episodes = 300;
        form.ApplyEpisodesPerStage();
        Assert.AreEqual(300, form.Stages[0].Episodes);

        form.EpisodesPerStage = 20_000;
        form.ApplyEpisodesPerStage();
        Assert.IsTrue(form.Stages.All(stage => stage.Episodes == 20_000));
        form.Stages[1].Episodes = 500;
        form.ApplyEpisodesPerStage();
        Assert.AreEqual(500, form.Stages[1].Episodes);

        foreach (var wrong in new int?[] { null, 99, 1_000_001 })
        {
            form.EpisodesPerStage = wrong;
            form.ApplyEpisodesPerStage();
        }

        Assert.AreSequenceEqual([20_000, 500, 20_000], form.Stages.Select(stage => stage.Episodes!.Value));
    }

    /// <summary>Host makes the same names, see EnemyTrainingRulesTests.</summary>
    [TestMethod]
    [DynamicData(nameof(TrainingNameCase.Keys), typeof(TrainingNameCase))]
    public void NameIsThatOfHost(string key)
    {
        var item = TrainingNameCase.Get(key);
        form.SetMode(item.Learns);
        form.SetEnemyWay(item.Way);
        form.SetEnemyValue(item.Enemies);
        (form.BlockSharePercent, form.VisionRadius, form.ActorSpeed) = (item.BlockSharePercent, item.HeroRadius, item.HeroSpeed);
        (form.EnemyVisionRadius, form.EnemySpeed) = (item.EnemyRadius, item.EnemySpeed);
        while (form.Stages.Count > item.Sizes.Count)
        {
            form.Remove(form.Stages[^1]);
        }

        foreach (var (stage, size, typed) in form.Stages.Zip(item.Sizes, item.TypedEnemies))
        {
            SetSize(stage, size.Width, size.Height);
            stage.TypedEnemyCount = typed;
        }

        Assert.AreEqual(item.Name, form.Name);
    }

    /// <summary>Spec 0021, requirements 22 and 23: the stage with the most cells decides, and only stages with enemies count.</summary>
    [TestMethod]
    public void NumberOfEnemiesBelongsToTheStage()
    {
        form.SetEnemyValue(3);
        Assert.AreSequenceEqual([3, 6, 9], form.Stages.Select(stage => stage.EnemyCount!.Value));
        form.SetEnemyWay(EnemyWay.PercentOfCells);
        Assert.AreSequenceEqual([3, 12, 27], form.Stages.Select(stage => stage.EnemyCount!.Value));

        SetSize(form.Stages[1], 50, 50);
        Assert.AreEqual(
            "Gives 75 enemies in stage 2 with 50x50, but at most 50 are possible. The largest value there is 2.01.",
            form.GetEnemyValueError(3));
        Assert.IsNull(form.GetTurnsError(form.Stages[1], 1_000));
        form.Stages[1].IsMarked = false;
        Assert.AreEqual(0, form.Stages[1].EnemyCount);
        Assert.IsNull(form.GetEnemyValueError(3));

        // 27 enemies with speed 2 and the hero with 3 make 57 steps in a turn.
        Assert.IsNull(form.GetTurnsError(form.Stages[2], 1_754));
        Assert.AreEqual(
            "At most 1,754: all actors together can make 100,000 steps.", form.GetTurnsError(form.Stages[2], 1_755));

        form.SetEnemyValue(1.5m);
        form.SetEnemyWay(EnemyWay.FixedNumber);
        Assert.AreEqual("Must be a whole number.", form.GetEnemyValueError(form.EnemyValue));
        Assert.IsNull(form.Stages[0].EnemyCount);
    }

    /// <summary>The field of the value says why, and the stages stay.</summary>
    [TestMethod]
    public void NothingIsProposedByItselfForTooManyEnemies()
    {
        form.SetEnemyWay(EnemyWay.PercentOfCells);
        form.SetEnemyValue(5.62m);
        Assert.IsFalse(form.NeedsProposal);
        Assert.IsNotNull(form.GetEnemyValueError(5.62m));
        form.SetEnemyValue(5.61m);
        Assert.IsTrue(form.NeedsProposal);
        Assert.IsNull(form.GetEnemyValueError(5.61m));
    }

    [TestMethod]
    public void NameOfHostFollowsTheSettings()
    {
        Assert.AreEqual("PPO 30x30 b20 r5 s3", form.NameOfHost);

        SetSize(form.Stages[1], 50, 10);
        Assert.AreEqual("PPO 30x30 b20 r5 s3", form.NameOfHost);
        SetSize(form.Stages[1], 100, 101);
        Assert.AreEqual("PPO 30x30 b20 r5 s3", form.NameOfHost);
        SetSize(form.Stages[1], 90, 10);
        form.BlockSharePercent = 0;
        form.VisionRadius = 10;

        Assert.AreEqual("PPO 90x10 b0 r10 s3", form.NameOfHost);

        form.Stages.ToList().ForEach(stage => stage.Width = null);
        Assert.AreEqual("PPO b0 r10 s3", form.NameOfHost);
    }

    [TestMethod]
    public void StagesAreAddedAndRemovedWithinTheirLimits()
    {
        var first = form.Stages[0];
        first.Episodes = 300;
        form.AddBelow(first);
        Assert.AreEqual((10, 10, 300, 200), (
            form.Stages[1].Width, form.Stages[1].Height, form.Stages[1].Episodes, form.Stages[1].MaxTurns));

        form.Stages[1].Width = 77;
        Assert.AreEqual(10, first.Width);
        form.Remove(first);
        Assert.AreSequenceEqual([77, 20, 30], form.Stages.Select(stage => stage.Width!.Value));

        while (form.CanAddStage)
        {
            form.AddBelow(form.Stages[^1]);
        }

        Assert.HasCount(10, form.Stages);
        while (form.CanRemoveStage)
        {
            form.Remove(form.Stages[0]);
        }

        Assert.HasCount(1, form.Stages);
        form.Remove(form.Stages[0]);
        Assert.HasCount(1, form.Stages);
    }

    /// <summary>AC-9 of spec 0015: two equal rows, and the refused one is the second.</summary>
    [TestMethod]
    public async Task ErrorOfTheServerStaysWithItsRow()
    {
        api.StartTraining = (_, _, _) => throw TestData.Refused("stages[1].width", "Not this one.");
        form.AddBelow(form.Stages[0]);
        var (first, second) = (form.Stages[0], form.Stages[1]);
        await form.StartAsync();
        Assert.IsNull(GetError(first));

        form.Remove(first);
        form.AddBelow(second);

        Assert.AreEqual("Not this one.", GetError(second));
        Assert.IsNull(GetError(form.Stages[1]));
        second.Width = 11;
        Assert.IsNull(GetError(second));

        string? GetError(TrainingStageFields stage) =>
            form.GetStageRefusal(stage, "width", sent => sent.Width, stage.Width);
    }

    [TestMethod]
    public async Task ProposalHasItsOwnEpisodesUntilTheUserSetsThem()
    {
        IReadOnlyList<ProposedStageDto> proposed = [new(50, 10, 700, 5, false, 0)];
        await form.ProposeAsync(_ => Task.FromResult(proposed));
        Assert.AreEqual(700, form.Stages.Single().Episodes);

        form.EpisodesPerStage = 20_000;
        await form.ProposeAsync(_ => Task.FromResult(proposed));
        Assert.AreEqual(20_000, form.Stages.Single().Episodes);

        form.EpisodesPerStage = 10_000;
        form.ApplyEpisodesPerStage();
        await form.ProposeAsync(_ => Task.FromResult(proposed));
        Assert.AreEqual(10_000, form.Stages.Single().Episodes);
    }

    [TestMethod]
    [DataRow(9, 30, 3)]
    [DataRow(30, null, 3)]
    [DataRow(30, 30, 11)]
    public async Task NothingIsProposedForAWrongSizeOrSpeed(int? width, int? height, int? speed)
    {
        (form.ProposalWidth, form.ProposalHeight, form.ActorSpeed) = (width, height, speed);

        Assert.IsFalse(form.CanPropose);
        await form.ProposeAsync(_ => throw new AssertFailedException("It was asked for."));
        Assert.HasCount(3, form.Stages);
    }

    /// <summary>RV-1 of spec 0014: a radius typed while this side learns is neither lost nor that of the model.</summary>
    [TestMethod]
    [DataRow(ActorSides.Hero, "Hero", "Enemies", 7)]
    [DataRow(ActorSides.Enemy, "Enemies", "Hero", 9)]
    public async Task LockedRadiusIsThatOfTheModelAfterEveryChangeOfTheMode(
        string side, string learning, string playing, int radiusOfModel)
    {
        var isHero = side == ActorSides.Hero;
        StartTrainingDto? sent = null;
        api.StartTraining = (training, _, _) =>
        {
            sent = training;
            throw TestData.Refused("name", "Not this one.");
        };
        var models = new ModelList();
        models.Show([TestData.Model, TestData.EnemyModel]);
        form.SetEnemyValue(1);
        form.SetMode(playing);
        Choose(BrainChoice.Of(TestData.Model.Id));
        await AssertRadiusAsync(radiusOfModel, isFixed: true);

        foreach (var mode in new[] { learning, "BothInTurns", "BothAtOnce" })
        {
            form.SetMode(mode);
            SetRadius(3);
            await AssertRadiusAsync(3, isFixed: false);

            form.SetMode(playing);
            await AssertRadiusAsync(radiusOfModel, isFixed: true);

            form.SetMode(mode);
            await AssertRadiusAsync(3, isFixed: false);
            form.SetMode(playing);
        }

        // It stays when another brain is chosen.
        Choose(new BrainChoice("Random"));
        await AssertRadiusAsync(radiusOfModel, isFixed: false);

        void Choose(BrainChoice brain)
        {
            if (isHero)
            {
                form.Choose(brain, models);
            }
            else
            {
                form.ChooseForEnemies(brain, models);
            }
        }

        void SetRadius(int radius)
        {
            if (isHero)
            {
                form.VisionRadius = radius;
            }
            else
            {
                form.EnemyVisionRadius = radius;
            }
        }

        async Task AssertRadiusAsync(int expected, bool isFixed)
        {
            Assert.AreEqual(
                (expected, isFixed),
                isHero
                    ? (form.VisionRadius, form.IsVisionRadiusFixed)
                    : (form.EnemyVisionRadius, form.IsEnemyVisionRadiusFixed));
            await form.StartAsync();
            Assert.AreEqual(expected, isHero ? sent!.VisionRadius : sent!.Enemies!.VisionRadius);
        }
    }

    private static void SetSize(TrainingStageFields stage, int width, int height) =>
        (stage.Width, stage.Height) = (width, height);
}
