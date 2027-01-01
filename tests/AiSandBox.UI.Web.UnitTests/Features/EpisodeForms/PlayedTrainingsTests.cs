using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>
/// AC-37 and AC-38 of spec 0021: Run and Start series filled from a stage of a training of the enemies and of both sides. Every
/// setting differs from its default and from that of the other side.
/// </summary>
[TestClass]
public sealed class PlayedTrainingsTests
{
    /// <summary>Of the opponent that did not learn.</summary>
    private const long Opponent = 3;

    private const long Trained = 5;

    private static readonly TrainingSideDto Hero = new(ActorSides.Hero, 4, HasUsableModel: true, SeesEnemies: true);
    private static readonly TrainingSideDto Enemy = new(ActorSides.Enemy, 4, HasUsableModel: true, SeesEnemies: true);

    private readonly List<IEpisodeSettingsDto> sent = [];

    private TrainingDto training = TestData.CreateTraining(
        Trained,
        TrainingStates.Completed,
        TestData.CreateStage(1, TrainingStageStates.Finished, 1, 1) with { Width = 14, Height = 12, MaxTurns = 99, WithEnemies = true },
        TestData.CreateStage(2, TrainingStageStates.Finished, 1, 1) with { Width = 41, Height = 23, MaxTurns = 321, WithEnemies = true }) with
    {
        BlockSharePercent = 17,
        ActorSpeed = 5,
        VisionRadius = 8,
        Enemies = new EnemiesDto
        {
            Way = "Per10x10ByArea", Value = 0.75m, Count = null, Distance = 7, Speed = 4, VisionRadius = 9, Brain = null,
        },
    };

    [TestMethod]
    [DataRow(true, 2)]
    [DataRow(false, 2)]
    [DataRow(true, 1)]
    [DataRow(false, 1)]
    public async Task HeroThatDidNotLearnPlaysWithItsModel(bool isLiveRun, int stage)
    {
        training = training with
        {
            Learns = "Enemies", Sides = [Enemy], Brain = "TrainedModel", ModelId = Opponent, ModelName = TestData.Model.Name,
            VisionRadius = 7,
        };

        await AssertSentAsync(isLiveRun, stage, "TrainedModel", Opponent, heroRadius: 7);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task HeroThatDidNotLearnPlaysWithItsBrain(bool isLiveRun)
    {
        training = training with { Learns = "Enemies", Sides = [Enemy], Brain = "GoRight" };

        await AssertSentAsync(isLiveRun, stage: 2, "GoRight", hero: null, heroRadius: 8);
    }

    [TestMethod]
    [DataRow("BothInTurns", true, 2)]
    [DataRow("BothAtOnce", false, 2)]
    [DataRow("BothAtOnce", true, 1)]
    public async Task BothSidesPlayWithTheModelsOfTheTraining(string learns, bool isLiveRun, int stage)
    {
        training = training with { Learns = learns, Sides = [Hero, Enemy], ThresholdPercent = null };

        await AssertSentAsync(isLiveRun, stage, "TrainedModel", Trained, heroRadius: 8);
    }

    /// <summary>The hero has never learned: its brain is empty and marked, and that of the enemies is their new model.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task HeroWithoutAModelHasToGetABrain(bool isLiveRun)
    {
        training = training with { Learns = "BothInTurns", Sides = [Hero with { HasUsableModel = false }, Enemy], ThresholdPercent = null };
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, stage: 2);
        page.WaitForAssertion(() => Assert.Contains("The training has no model of the hero", page.Markup));
        Assert.StartsWith("Must be one of", page.GetDescription("Brain").TextContent.Trim());

        page.Click("Run");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);
        UiTestContext.ChooseBrain(page, page, "GoRight");
        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(("GoRight", null, Trained), (sent[0].Brain, sent[0].ModelId, sent[0].Enemies!.ModelId));
    }

    /// <summary>
    /// The stage had no enemies, so their deleted model is not needed, until the user switches the enemies on. The way of the training
    /// is there.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task DeletedModelOfTheEnemiesIsNeededOnlyWhenTheUserAddsEnemies(bool isLiveRun)
    {
        training = training with
        {
            Learns = "Hero",
            Sides = [Hero],
            Stages = [training.Stages[0] with { WithEnemies = false }, training.Stages[1]],
            Enemies = training.Enemies with { Brain = "TrainedModel", ModelId = Opponent, ModelName = "Hunter", ModelDeleted = true },
        };
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, stage: 1);
        page.WaitForAssertion(() => Assert.AreEqual("0", page.GetValue("Enemies: the value")));

        await page.SetAsync("Enemies: the value", "2");
        page.Click("Run");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);
        page.WaitForAssertion(() => Assert.AreEqual("true", page.GetInput("Enemy brain").GetAttribute("aria-invalid")));

        await page.SetAsync("Enemies: the value", "0");
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(new EnemySettingsDto { Way = "Per10x10ByArea", Value = 0 }, sent[0].Enemies);
    }

    /// <summary>Spec 0023, AC-6: the typed number of a stage does not follow from the setting of the training.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TypedNumberOfAStageBecomesAFixedNumber(bool isLiveRun)
    {
        training = training with
        {
            Learns = "Hero",
            Sides = [Hero],
            Stages = [training.Stages[0], training.Stages[1] with { EnemyCount = 4, IsEnemyCountTyped = true }],
            Enemies = training.Enemies with { Brain = "Random" },
        };
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, stage: 2);
        page.WaitForAssertion(() => Assert.AreEqual("4", page.GetValue("Enemies: the value")));

        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(
            new EnemySettingsDto { Count = 4, Distance = 7, Speed = 4, VisionRadius = 9, Brain = "Random" }, sent[0].Enemies);
    }

    /// <summary>What the user changes after the form was filled is what is sent; the seed is empty before.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ChangesOfTheUserAreSentWithTheRestOfTheTraining(bool isLiveRun)
    {
        training = training with { Learns = "Hero", Sides = [Hero], Enemies = training.Enemies with { Brain = "Random" } };
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, stage: 2);
        page.WaitForAssertion(() => Assert.AreEqual("41", page.GetValue("Width")));

        await page.SetAsync("Width", "20");
        await page.SetAsync(isLiveRun ? "Seed" : "Seed of all series", "-5");
        // It is polled meanwhile, but never fills the form again.
        training = training with { BlockSharePercent = 3 };
        await context.AdvanceAsync(page, 10);
        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual((20, 23, 17, 321, -5L), (
            sent[0].Width, sent[0].Height, sent[0].BlockSharePercent, sent[0].MaxTurns,
            sent[0] is StartLiveRunDto run ? run.Seed : ((StartSeriesDto)sent[0]).Seed));
    }

    private async Task AssertSentAsync(bool isLiveRun, int stage, string heroBrain, long? hero, int heroRadius)
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun, stage);
        page.WaitForAssertion(() => Assert.Contains("Filled from", page.Markup));
        Assert.IsEmpty(sent);

        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var shown = training.Stages[stage - 1];
        var enemies = new EnemySettingsDto
        {
            Way = "Per10x10ByArea", Value = 0.75m, Distance = 7, Speed = 4, VisionRadius = 9, Brain = "TrainedModel", ModelId = Trained,
        };
        IEpisodeSettingsDto expected = isLiveRun
            ? new StartLiveRunDto
            {
                Width = shown.Width, Height = shown.Height, BlockSharePercent = 17, MaxTurns = shown.MaxTurns, ActorSpeed = 5,
                VisionRadius = heroRadius, Brain = heroBrain, ModelId = hero, Enemies = enemies, Seed = null,
            }
            : new StartSeriesDto
            {
                Episodes = 100, Width = shown.Width, Height = shown.Height, BlockSharePercent = 17, MaxTurns = shown.MaxTurns,
                ActorSpeed = 5, VisionRadius = heroRadius, Brain = heroBrain, ModelId = hero, Enemies = enemies, Seed = null,
            };
        // The common seed of the page is drawn by the form when it is empty, so that all its series get the same one.
        Assert.AreEqual(expected, sent[0] is StartSeriesDto series ? series with { Seed = null } : sent[0]);
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>(
        [
            TestData.Model, TestData.EnemyModel,
            TestData.Model with { Id = Trained, Name = training.Name, VisionRadius = 8 },
            TestData.EnemyModel with { Id = Trained, Name = training.Name, VisionRadius = 9 },
        ]);
        context.Api.Training = (_, _) => Task.FromResult(training);
        context.Api.StartSeries = (start, _, _) =>
        {
            sent.Add(start);
            return Task.FromResult(new SeriesStartedDto(17, 5));
        };
        context.Api.StartLiveRun = (start, _) =>
        {
            sent.Add(start);
            throw TestData.Refused("seed", "Enough for this test.");
        };
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, bool isLiveRun, int stage)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(
            isLiveRun ? Routes.GetRun(Trained, stage) : Routes.GetStartSeries(Trained, stage));
        return isLiveRun ? context.RenderPage<RunPage>() : context.RenderPage<StartSeriesPage>();
    }
}
