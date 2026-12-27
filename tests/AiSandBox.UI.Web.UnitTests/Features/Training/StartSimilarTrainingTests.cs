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
                ThresholdPercent = 30,
                Seed = -7,
            },
            sent[0] with { Stages = null });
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
        await page.SetAsync(EnemyAmounts.ValueLabel, "2");
        page.WaitForAssertion(() => Assert.AreEqual("2", page.GetRows(Stages)[2][6]));
        Assert.AreEqual("80", page.GetValue("Threshold, % of found exits"));
        await page.SetAsync(EnemyAmounts.ValueLabel, "0");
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
        await page.SetAsync(EnemyAmounts.ValueLabel, "1.5");
        page.WaitForAssertion(() => Assert.DoesNotContain(Reason, GetHint()));

        page.Click("Propose stages");
        page.WaitForAssertion(() => Assert.Contains(Reason, GetHint()));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));

        string GetHint() => page.GetDescription(EnemyAmounts.ValueLabel).TextContent;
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
