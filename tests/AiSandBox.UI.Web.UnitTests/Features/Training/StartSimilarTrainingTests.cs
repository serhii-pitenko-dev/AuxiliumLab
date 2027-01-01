using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Spec 0021, requirement 11: New training filled from a training. And what requirement 23 says about its proposal.</summary>
[TestClass]
public sealed class StartSimilarTrainingTests
{
    private const string Stages = ".new-stages";

    private readonly List<StartTrainingDto> sent = [];

    private TrainingDto training = TestData.CreateTraining(
        5,
        TrainingStates.Failed,
        TestData.CreateStage(1) with { EpisodesToPlay = 300, MaxTurns = 111 },
        TestData.CreateStage(4) with { EpisodesToPlay = 700, WithEnemies = true, EnemyCount = 10 },
        TestData.CreateStage(2) with { WithEnemies = true, EnemyCount = 5 }) with
    {
        BlockSharePercent = 11,
        ActorSpeed = 4,
        VisionRadius = 6,
        Enemies = new EnemiesDto
        {
            Way = "PercentOfCells", Value = 1.25m, Count = null, Distance = 6, Speed = 3, VisionRadius = 9, Brain = "TrainedModel",
            ModelId = 3, ModelName = TestData.EnemyModel.Name,
        },
        ExitReward = 2.5m,
        CaughtPenalty = -0.5m,
        Penalty = -3,
        WallPenalty = -0.0005m,
        ThresholdPercent = 30,
        Seed = -7,
    };

    [TestMethod]
    public async Task UnchangedCopySendsTheSameSettingsStagesAndSeed()
    {
        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.AreEqual("PPO hero 40x40 b11 r6 s4 e1.25%", page.GetValue("Name"));
        Assert.AreEqual(("40", "40", "10000"), (page.GetValue("Width"), page.GetValue("Height"), page.GetValue("Episodes per stage")));
        Assert.DoesNotContain("propose", string.Join(' ', context.Api.Calls));

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreSequenceEqual(
            [
                new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 300, MaxTurns = 111, WithEnemies = false },
                new StartTrainingStageDto { Width = 40, Height = 40, Episodes = 700, MaxTurns = 800, WithEnemies = true },
                new StartTrainingStageDto { Width = 20, Height = 20, Episodes = 10_000, MaxTurns = 400, WithEnemies = true },
            ],
            sent[0].Stages!);
        Assert.AreEqual(
            new StartTrainingDto
            {
                Name = null,
                Learns = "Hero",
                BlockSharePercent = 11,
                ActorSpeed = 4,
                VisionRadius = 6,
                Enemies = new EnemySettingsDto
                {
                    Way = "PercentOfCells", Value = 1.25m, Distance = 6, Speed = 3, VisionRadius = 9, Brain = "TrainedModel", ModelId = 3,
                },
                ExitReward = 2.5m,
                CaughtPenalty = -0.5m,
                Penalty = -3,
                WallPenalty = -0.0005m,
                ThresholdPercent = 30,
                Seed = -7,
            },
            sent[0] with { Stages = null });
    }

    /// <summary>The other three modes, with everything that only they have.</summary>
    [TestMethod]
    [DataRow("Enemies")]
    [DataRow("BothInTurns")]
    [DataRow("BothAtOnce")]
    public async Task UnchangedCopyOfEveryModeSendsWhatTheTrainingHas(string learns)
    {
        var isJoint = learns != "Enemies";
        var rewards = new EnemyRewardsDto { CatchReward = 3.25m, CatchBonus = 0, ExitPenalty = -0.75m, Penalty = -2.5m, WallPenalty = -0.005m };
        training = training with
        {
            Learns = learns,
            LearningsPerPhase = learns == "BothInTurns" ? 9 : null,
            Stages = [.. training.Stages.Select(stage => stage with { WithEnemies = true })],
            Brain = isJoint ? null : "TrainedModel",
            ModelId = isJoint ? null : 3,
            ModelName = isJoint ? null : TestData.Model.Name,
            Enemies = training.Enemies with { Brain = null, ModelId = null, ModelName = null },
            ExitReward = isJoint ? 2.5m : null,
            CaughtPenalty = isJoint ? -0.5m : null,
            Penalty = isJoint ? -3 : null,
            WallPenalty = isJoint ? -0.0001m : null,
            EnemyRewards = rewards,
            ThresholdPercent = isJoint ? null : 77,
        };
        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.AreEqual(isJoint ? 0 : 1, page.GetInputs("Threshold, % of catches").Count);
        Assert.IsEmpty(sent);

        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsTrue(sent[0].Stages!.All(stage => stage!.WithEnemies == true));
        Assert.AreSequenceEqual([111, 800, 400], sent[0].Stages!.Select(stage => stage!.MaxTurns!.Value));
        Assert.AreEqual(
            new StartTrainingDto
            {
                Name = null,
                Learns = learns,
                LearningsPerPhase = training.LearningsPerPhase,
                BlockSharePercent = 11,
                ActorSpeed = 4,
                VisionRadius = 6,
                Brain = training.Brain,
                ModelId = training.ModelId,
                Enemies = new EnemySettingsDto { Way = "PercentOfCells", Value = 1.25m, Distance = 6, Speed = 3, VisionRadius = 9 },
                ExitReward = training.ExitReward,
                CaughtPenalty = training.CaughtPenalty,
                Penalty = training.Penalty,
                WallPenalty = training.WallPenalty,
                EnemyRewards = rewards,
                ThresholdPercent = training.ThresholdPercent,
                Seed = -7,
            },
            sent[0] with { Stages = null });
    }

    /// <summary>AC-16: in every order of the options, the models and the source. A change of the user stays.</summary>
    [TestMethod]
    [DataRow("options models source")]
    [DataRow("options source models")]
    [DataRow("models options source")]
    [DataRow("models source options")]
    [DataRow("source options models")]
    [DataRow("source models options")]
    public async Task AnswersInEveryOrderGiveTheValuesOfTheTraining(string order)
    {
        await using var context = CreateContext();
        var options = new TaskCompletionSource<OptionsDto>();
        var models = new TaskCompletionSource<IReadOnlyList<ModelDto>>();
        var source = new TaskCompletionSource<TrainingDto>();
        context.Api.Options = _ => options.Task;
        context.Api.Models = _ => models.Task;
        context.Api.Training = (_, _) => source.Task;
        var page = Render(context);
        var isChanged = false;

        foreach (var answer in order.Split(' '))
        {
            Assert.IsTrue(page.GetButton("Start").IsDisabled(), answer);
            await page.InvokeAsync(() =>
            {
                switch (answer)
                {
                    case "options": options.SetResult(TestData.Options); break;
                    case "models": models.SetResult([TestData.Model, TestData.EnemyModel]); break;
                    default: source.SetResult(training); break;
                }
            });
            if (!isChanged && page.GetInputs("Block share, %").Count == 1)
            {
                isChanged = true;
                await page.SetAsync("Block share, %", "12");
            }
        }

        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Start").IsDisabled()));
        Assert.AreEqual(("12", "6"), (page.GetValue("Block share, %"), page.GetValue("Vision radius")));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual((12, -7L, 300), (sent[0].BlockSharePercent, sent[0].Seed, sent[0].Stages![0]!.Episodes));
    }

    /// <summary>A copied setting that is changed changes only itself, and the automatic name follows it.</summary>
    [TestMethod]
    public async Task ChangedCopyIsSentWithItsChangeAndTheNameFollows()
    {
        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        Assert.IsFalse(page.GetInput("Keep my name").HasAttribute("checked"));
        Assert.Contains(training.Name, page.Markup);

        await page.SetAsync("Hero speed", "2");
        await page.SetAsync("Seed", "");
        page.WaitForAssertion(() => Assert.AreEqual("PPO hero 40x40 b11 r6 s2 e1.25%", page.GetValue("Name")));
        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual((2, null, null, 30), (sent[0].ActorSpeed, sent[0].Seed, sent[0].Name, sent[0].ThresholdPercent));
        Assert.AreSequenceEqual([111, 800, 400], sent[0].Stages!.Select(stage => stage!.MaxTurns!.Value));
    }

    /// <summary>Started before there were ways, sides and the threshold of today.</summary>
    [TestMethod]
    public async Task OldTrainingWithoutEnemiesKeepsItsThresholdAndItsStages()
    {
        await using var context = CreateContext();
        training = TestData.CreateTraining(5, TrainingStates.Completed);
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));

        // Copied: it does not follow the settings any more, and no proposal replaces the stages.
        await page.SetAsync("Enemies: the value", "2");
        page.WaitForAssertion(() => Assert.AreEqual("2", page.GetValue("Enemies of stage 3")));
        Assert.AreEqual("80", page.GetValue("Threshold, % of found exits"));
        await page.SetAsync("Enemies: the value", "0");
        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual((80, null, null), (sent[0].ThresholdPercent, sent[0].Enemies, sent[0].CaughtPenalty));
        Assert.DoesNotContain("propose", string.Join(' ', context.Api.Calls));
    }

    [TestMethod]
    public async Task DeletedModelOfTheOpponentHasToBeReplaced()
    {
        await using var context = CreateContext();
        training = training with
        {
            BlockSharePercent = 51, Enemies = training.Enemies with { ModelDeleted = true, ModelName = "Hunter" },
        };
        var page = Render(context);

        page.WaitForAssertion(() => Assert.StartsWith("Must be one of", page.GetDescription("Enemy brain").TextContent.Trim()));
        Assert.Contains("The model Hunter of the enemies is deleted.", page.Markup);
        Assert.AreEqual("51", page.GetValue("Block share, %"));
        Assert.AreEqual("Must be 0 to 50.", page.GetDescription("Block share, %").TextContent.Trim());
        page.Click("Start");
        Assert.IsEmpty(sent);

        await page.SetAsync("Block share, %", "50");
        UiTestContext.ChooseBrain(page, page, "Chaser", "Enemy brain");
        page.Click("Start");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(("Chaser", null, 9), (sent[0].Enemies!.Brain, sent[0].Enemies!.ModelId, sent[0].Enemies!.VisionRadius));
    }

    [TestMethod]
    [DataRow("99")]
    [DataRow("")]
    [DataRow("x")]
    public async Task UnknownTrainingGivesTheDefaults(string id)
    {
        await using var context = CreateContext();
        var page = Render(context, id);

        page.WaitForAssertion(() => Assert.AreEqual("30", page.GetValue("Width of stage 3")));
        Assert.Contains("does not exist, or no longer. The form has its defaults.", page.Markup);
        Assert.IsFalse(page.GetButton("Start").IsDisabled());
    }

    [TestMethod]
    public async Task TrainingThatCannotBeReadGivesNoDefaults()
    {
        await using var context = CreateContext();
        var read = context.Api.Training;
        context.Api.Training = (_, _) => throw TestData.NotReady();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.Contains("Training 5 cannot be read now", page.Markup));
        Assert.IsTrue(page.GetButton("Start").IsDisabled());
        Assert.IsEmpty(page.GetInputs("Name"));

        context.Api.Training = read;
        page.Click("Try again");

        page.WaitForAssertion(() => Assert.AreEqual("11", page.GetValue("Block share, %")));
    }

    /// <summary>The stages in the table are valid, so the reason is no error of the value.</summary>
    [TestMethod]
    public async Task ReasonOfAProposalWithTooManyEnemiesStandsAtTheValueAndDoesNotHinderTheStart()
    {
        const string Reason = "Gives 75 enemies.";
        await using var context = CreateContext();
        var page = Render(context);
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        context.Api.ProposedStages = (_, _) => throw TestData.Refused("enemyValue", Reason);

        page.Click("Propose stages");
        page.WaitForAssertion(() => Assert.Contains("No stages for 40x40 were proposed: " + Reason, GetHint()));
        await page.SetAsync("Enemies: the value", "1.5");
        page.WaitForAssertion(() => Assert.DoesNotContain(Reason, GetHint()));

        page.Click("Propose stages");
        page.WaitForAssertion(() => Assert.Contains(Reason, GetHint()));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));

        string GetHint() => page.GetDescription("Enemies: the value").TextContent;
    }

    /// <summary>
    /// Requirement 23 with a new training: a proposal for a larger map is refused, the stages in the table are valid and can be started.
    /// Another way of the same value is possible there, so the reason goes and the stages for that map come.
    /// </summary>
    [TestMethod]
    public async Task RefusedProposalLeavesTheStagesOfANewTraining()
    {
        const string Reason = "2.02% of cells gives 51 enemies.";
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        page.WaitForAssertion(() => Assert.HasCount(3, page.GetRows(Stages)));
        await page.ChooseWayAsync(EnemyWay.PercentOfCells);
        await page.SetAsync("Enemies: the value", "2.02");
        page.WaitForAssertion(() => Assert.IsFalse(page.GetButton("Propose stages").IsDisabled()));
        var before = page.GetRows(Stages);
        context.Api.ProposedStages = (query, _) => query.EnemyWay == "PercentOfCells"
            ? throw TestData.Refused("enemyValue", Reason)
            : Task.FromResult<IReadOnlyList<ProposedStageDto>>([new(50, 50, 10_000, 1000, true, 10)]);
        await page.SetAsync("Width", "50");
        await page.SetAsync("Height", "50");

        page.Click("Propose stages");

        page.WaitForAssertion(() => Assert.Contains($"No stages for 50x50 were proposed: {Reason}", GetValueText()));
        Assert.AreNotEqual("true", page.GetInput("Enemies: the value").GetAttribute("aria-invalid"));
        Assert.IsFalse(page.IsHintOnlyWithFocus("Enemies: the value"));
        Assert.AreEqual(before.Length, page.GetRows(Stages).Length);
        Assert.AreSequenceEqual(before.SelectMany(row => row), page.GetRows(Stages).SelectMany(row => row));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(2.02m, sent[0].Enemies!.Value);

        await page.ChooseWayAsync(EnemyWay.Per10x10BySide);
        page.WaitForAssertion(() => Assert.DoesNotContain(Reason, GetValueText()));
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetRows(Stages)));

        string GetValueText() => page.GetDescription("Enemies: the value").TextContent;
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, TestData.EnemyModel]);
        context.Api.Training = (id, _) =>
            id == 5 ? Task.FromResult(training) : throw new ApiException(ErrorCodes.TrainingNotFound, 404);
        context.Api.StartTraining = (start, _, _) =>
        {
            sent.Add(start);
            throw TestData.Refused("seed", "Enough for this test.");
        };
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, string id = "5")
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo($"{Routes.StartTraining}?like={id}");
        return context.RenderPage<StartTrainingPage>();
    }
}
