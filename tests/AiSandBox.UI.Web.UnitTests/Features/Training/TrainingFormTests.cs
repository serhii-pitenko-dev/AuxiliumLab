using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>What the form of a training calculates (spec 0013, requirements 4, 5 and 19).</summary>
[TestClass]
public sealed class TrainingFormTests
{
    private readonly TrainingForm form = new(
        TestData.Options.Training, new CommandSender(new FakeApi(), new FakeTimeProvider(TestData.Now)));

    [TestMethod]
    [DataRow(10, 600, 2_048, 8)]
    [DataRow(20, 1_200, 3_600, 4)]
    [DataRow(30, 1_800, 5_400, 3)]
    [DataRow(50, 3_000, 9_000, 1)]
    [DataRow(100, 6_000, 18_000, 1)]
    public void StageHasTheValuesOfTheSpec(int side, int longest, int stepsPerGame, int games)
    {
        form.LargestMap = 100;

        var stage = form.Stages.Single(item => item.Side == side);

        Assert.AreEqual((longest, stepsPerGame, games), (stage.LongestEpisode, stage.StepsPerGame, stage.Games));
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

        Assert.IsNull(stage.LongestEpisode);
        Assert.IsNull(stage.PenaltyPerStep);
        Assert.IsNull(stage.StepsPerGame);
        Assert.IsNull(stage.Games);
    }

    [TestMethod]
    public void RewardsFollowTheirFields()
    {
        Assert.AreEqual(0.5m, form.HalfwayReward);
        Assert.AreEqual(-1m / 600, form.Stages[0].PenaltyPerStep);

        form.ExitReward = 5;
        form.Penalty = -3;

        Assert.AreEqual(3.5m, form.HalfwayReward);
        Assert.AreEqual(-3m / 600, form.Stages[0].PenaltyPerStep);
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

    /// <summary>AC-11 of spec 0010.</summary>
    [TestMethod]
    [DataRow("")]
    [DataRow(null)]
    [DataRow("PPO 50x50 b20 r5")]
    public void EmptiedOrDefaultNameFollowsTheSettings(string? name)
    {
        form.Name = "Mine";
        form.LargestMap = 50;
        Assert.AreEqual("Mine", form.Name);

        form.Name = name;
        form.VisionRadius = 7;

        Assert.IsTrue(form.HasNameOfHost);
        Assert.AreEqual("PPO 50x50 b20 r7", form.Name);
    }

    [TestMethod]
    public void TypedNameThatASettingMatchesLaterStaysTheUsers()
    {
        form.Name = "PPO 50x50 b20 r5";

        form.LargestMap = 50;
        Assert.IsFalse(form.HasNameOfHost);
        form.LargestMap = 20;

        Assert.AreEqual("PPO 50x50 b20 r5", form.Name);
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

        form.LargestMap = 100;
        Assert.AreEqual(500, form.Stages[1].Episodes);
        Assert.IsTrue(form.Stages.Where(stage => stage.Side != 20).All(stage => stage.Episodes == 20_000));
    }

    [TestMethod]
    public void NameOfHostFollowsTheSettings()
    {
        Assert.AreEqual("PPO 30x30 b20 r5", form.NameOfHost);

        form.LargestMap = 50;
        form.BlockSharePercent = 0;
        form.VisionRadius = 10;

        Assert.AreEqual("PPO 50x50 b0 r10", form.NameOfHost);
    }
}
