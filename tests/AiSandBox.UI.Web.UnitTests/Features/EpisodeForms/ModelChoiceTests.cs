using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>AC-21 of spec 0013: the models in the forms of Run and Start series.</summary>
[TestClass]
public sealed class ModelChoiceTests
{
    private static readonly ModelDto Failed = new(
        2, "Half", ActorSides.Hero, VisionRadius: 3, SeesEnemies: true, TrainingFailed: true);

    private static readonly string[] Choices =
        [UiTestContext.RandomInList, UiTestContext.GoRightInList, TestData.Model.Name, "Half (training failed)"];

    private readonly List<IEpisodeSettingsDto> sent = [];
    private readonly List<PresetDto> presets = [TestData.DefaultPreset];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ChosenModelLocksItsRadiusAndIsSent(bool isLiveRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun);

        Assert.AreSequenceEqual(Choices, UiTestContext.ChooseBrain(page, page, TestData.Model.Name));

        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Vision radius").IsDisabled()));
        Assert.AreEqual("7", page.GetValue("Vision radius"));
        Assert.IsFalse(page.GetInput("Width").IsDisabled());
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(("TrainedModel", 3L, 7), (sent[0].Brain, sent[0].ModelId, sent[0].VisionRadius));
    }

    /// <summary>Spec 0014, AC-21: the lock belongs to the side of the model.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ModelOfTheHeroLocksOnlyItsOwnRadius(bool isLiveRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun);
        await page.SetAsync("Enemies: the value", "2");

        UiTestContext.ChooseBrain(page, page, TestData.Model.Name);

        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Vision radius").IsDisabled()));
        Assert.IsFalse(page.GetInput("Enemy vision radius").IsDisabled());
        await page.SetAsync("Enemy vision radius", "9");
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(("TrainedModel", 3L, 7), (sent[0].Brain, sent[0].ModelId, sent[0].VisionRadius));
        Assert.AreEqual(
            new EnemySettingsDto { Count = 2, Distance = 5, Speed = 2, VisionRadius = 9, Brain = "Chaser" }, sent[0].Enemies);
    }

    /// <summary>AC-3 of spec 0010.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ReasonOfALockedFieldIsAlwaysShownAndConnected(bool isLiveRun)
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => throw TestData.NotReady();
        var page = Render(context, isLiveRun);
        Assert.IsTrue(page.IsHintOnlyWithFocus("Vision radius"));
        Assert.AreEqual("-1 to 100, -1: the whole map", page.GetDescription("Vision radius").TextContent.Trim());

        UiTestContext.ChooseBrain(page, page, TestData.Model.Name);

        page.WaitForAssertion(() =>
            Assert.AreEqual("The one of the model", page.GetDescription("Vision radius").TextContent.Trim()));
        Assert.IsFalse(page.IsHintOnlyWithFocus("Vision radius"));
        Assert.StartsWith("Presets are not available", page.GetDescription("Preset").TextContent.Trim());
        Assert.IsFalse(page.IsHintOnlyWithFocus("Preset"));
    }

    [TestMethod]
    public async Task ErrorOfALockedFieldKeepsItsReason()
    {
        await using var context = CreateContext();
        context.Api.StartLiveRun = (_, _) => throw TestData.Refused("visionRadius", "Not seven.");
        var page = Render(context, isLiveRun: true);
        UiTestContext.ChooseBrain(page, page, TestData.Model.Name);

        page.Click("Run");

        page.WaitForAssertion(() => Assert.AreEqual(
            "Not seven. The one of the model", page.GetDescription("Vision radius").TextContent.Trim()));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task EveryFieldAndIconHasItsFullLabel(bool isLiveRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun);

        string[] labels =
        [
            "Preset", "Brain", "Width", "Height", "Block share, %", "Maximum turns", "Hero speed",
            "Vision radius", .. isLiveRun
                ? new[] { "Seed", "Steps per second", "Pause between turns, s" }
                : ["Seed of all series", "Episodes", "Threads"],
        ];
        foreach (var label in labels)
        {
            Assert.AreEqual(label, page.GetInput(label).GetAttribute("aria-label"));
            Assert.AreEqual(label, page.GetHelp(label).Setting.Label);
            Assert.AreEqual(page.GetHelp(label).Setting.Explanation, page.GetExplanation(page.GetInput(label)));
        }

        foreach (var icon in new[] { "Save as preset" })
        {
            Assert.AreEqual(icon, page.GetButton(icon).Closest("[title]")!.GetAttribute("title"));
        }
    }

    /// <summary>AC-21 of spec 0014.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ModelOfTheEnemiesLocksOnlyTheirRadius(bool isLiveRun)
    {
        await using var context = CreateContext();
        var old = Failed with { SeesEnemies = false };
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, old, TestData.EnemyModel]);
        var page = Render(context, isLiveRun);
        await page.SetAsync("Enemies: the value", "2");

        Assert.AreSequenceEqual(
            [UiTestContext.RandomInList, UiTestContext.ChaserInList, TestData.EnemyModel.Name],
            UiTestContext.ChooseBrain(page, page, TestData.EnemyModel.Name, "Enemy brain"));

        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput("Enemy vision radius").IsDisabled()));
        Assert.AreEqual("The one of the model", page.GetDescription("Enemy vision radius").TextContent.Trim());
        Assert.IsFalse(page.GetInput("Vision radius").IsDisabled());
        Assert.AreSequenceEqual(
            [UiTestContext.RandomInList, UiTestContext.GoRightInList, TestData.Model.Name, "Half (training failed, does not see enemies)"],
            UiTestContext.ChooseBrain(page, page, "GoRight"));
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(("GoRight", null), (sent[0].Brain, sent[0].ModelId));
        Assert.AreEqual(
            new EnemySettingsDto { Count = 2, Distance = 5, Speed = 2, VisionRadius = 9, Brain = "TrainedModel", ModelId = 3 },
            sent[0].Enemies);
    }

    [TestMethod]
    public async Task OtherBrainUnlocksTheRadiusAndSendsNoModel()
    {
        await using var context = CreateContext();
        var page = Render(context, isLiveRun: false);
        UiTestContext.ChooseBrain(page, page, TestData.Model.Name);

        UiTestContext.ChooseBrain(page, page, "GoRight");

        page.WaitForAssertion(() => Assert.IsFalse(page.GetInput("Vision radius").IsDisabled()));
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(("GoRight", null), (sent[0].Brain, sent[0].ModelId));
    }

    [TestMethod]
    public async Task PresetWithAModelNamesItWithoutTheListAndIsSent()
    {
        await using var context = CreateContext();
        context.Api.Models = _ => throw TestData.NotReady();
        presets[0] = TestData.DefaultPreset with
        {
            Brain = "TrainedModel", ModelId = 3, ModelName = TestData.Model.Name, VisionRadius = 7,
        };

        var page = Render(context, isLiveRun: false);

        page.WaitForAssertion(() => Assert.AreEqual(TestData.Model.Name, GetBrain(page)));
        Assert.IsTrue(page.GetInput("Vision radius").IsDisabled());
        Assert.Contains("Trained models are not available", page.Markup);
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(3, sent[0].ModelId);
    }

    [TestMethod]
    public async Task DuplicateAndNewPresetKeepTheModel()
    {
        await using var context = CreateContext();
        SavePresetDto? saved = null;
        context.Api.SavePreset = (preset, _) =>
        {
            saved = preset;
            throw TestData.Refused("name", "Enough for this test.");
        };
        var page = Render(context, isLiveRun: false);
        UiTestContext.ChooseBrain(page, page, TestData.Model.Name);

        page.Click("Save as preset");
        await page.WaitForElement(".mud-dialog input").ChangeAsync("Mine");
        page.ClickDialog("Save");
        page.WaitForAssertion(() => Assert.IsNotNull(saved));
        Assert.AreEqual(("Mine", "TrainedModel", 3L, 7), (saved!.Name, saved.Brain, saved.ModelId, saved.VisionRadius));
        page.ClickDialog("Back");
        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));

        page.Click("Duplicate");
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.IsTrue(sent.All(series => (series.Brain, series.ModelId, series.VisionRadius) == ("TrainedModel", 3L, 7)));
    }

    [TestMethod]
    public async Task RefusedModelIsAnErrorOfTheBrain()
    {
        await using var context = CreateContext();
        context.Api.StartLiveRun = (_, _) => throw TestData.Refused("modelId", "Not this model.");
        var page = Render(context, isLiveRun: true);
        UiTestContext.ChooseBrain(page, page, TestData.Model.Name);

        page.Click("Run");

        page.WaitForAssertion(() => Assert.Contains("Not this model.", page.Markup));
        UiTestContext.ChooseBrain(page, page, "Random");
        page.WaitForAssertion(() => Assert.DoesNotContain("Not this model.", page.Markup));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([.. presets]);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, Failed]);
        context.Api.StartSeries = (series, _, _) =>
        {
            sent.Add(series);
            return Task.FromResult(new SeriesStartedDto(16, 5));
        };
        context.Api.StartLiveRun = (liveRun, _) =>
        {
            sent.Add(liveRun);
            throw TestData.Refused("seed", "Enough for this test.");
        };
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, bool isLiveRun) =>
        isLiveRun ? context.RenderPage<RunPage>() : context.RenderPage<StartSeriesPage>();

    private static string? GetBrain(IRenderedComponent<MainLayout> page) => page.GetValue("Brain");
}
