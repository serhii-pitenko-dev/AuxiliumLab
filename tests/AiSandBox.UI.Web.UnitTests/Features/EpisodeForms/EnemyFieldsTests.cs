using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>Spec 0014, requirement 27: the enemies in the forms of Run and Start series.</summary>
[TestClass]
public sealed class EnemyFieldsTests
{
    private const string Count = "Enemies: the value";
    private const string Distance = "Min distance to hero at start";
    private const string Speed = "Enemy speed";
    private const string Radius = "Enemy vision radius";
    private const string Brain = "Enemy brain";

    private static readonly string[] Others = [Distance, Speed, Radius, Brain];

    private readonly List<IEpisodeSettingsDto> sent = [];
    private readonly List<PresetDto> presets = [TestData.DefaultPreset];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OtherFieldsAreThereOnlyWithEnemiesAndAreSentAsChosen(bool isRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isRun);
        AssertHasOthers(page, isExpected: false);
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent[0].Enemies);

        AddRowWhenSent(page, isRun);
        // Two equal messages at the same moment cannot be shown.
        await context.AdvanceAsync(page, 1);
        await page.InvokeAsync(() => page.GetInputs(Count)[^1].ChangeAsync("3"));
        page.WaitForAssertion(() => AssertHasOthers(page, isExpected: true));
        Assert.AreEqual(("5", "2", "5", "Chaser"),
            (page.GetValue(Distance), page.GetValue(Speed), page.GetValue(Radius), page.GetValue(Brain)));
        await page.SetAsync(Distance, "7");
        await page.SetAsync(Speed, "4");
        await page.SetAsync(Radius, "-1");
        UiTestContext.ChooseBrain(page, page, "Random", Brain);
        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.AreEqual(
            new EnemySettingsDto { Count = 3, Distance = 7, Speed = 4, VisionRadius = -1, Brain = "Random" }, sent[1].Enemies);
    }

    /// <summary>What was typed there is neither an error nor sent, and is still there when the number is changed again.</summary>
    [TestMethod]
    public async Task HiddenFieldsHinderNothing()
    {
        await using var context = CreateContext();
        var page = Render(context, isRun: true);
        await page.SetAsync(Count, "2");
        await page.SetAsync(Speed, "3");
        await page.SetAsync(Distance, "101");
        page.Click("Run");
        page.WaitForAssertion(() => Assert.Contains("Must be 1 to 100.", page.GetDescription(Distance).TextContent));
        Assert.IsEmpty(sent);

        await page.SetAsync(Count, "0");
        AssertHasOthers(page, isExpected: false);
        Assert.AreEqual("Default", page.GetValue("Preset"));
        page.Click("Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent[0].Enemies);
        await page.SetAsync(Count, "1");
        Assert.AreEqual("3", page.GetValue(Speed));
    }

    [TestMethod]
    [DataRow("enemies.count", Count)]
    [DataRow("enemies.distance", Distance)]
    [DataRow("enemies.speed", Speed)]
    [DataRow("enemies.visionRadius", Radius)]
    [DataRow("enemies.brain", Brain)]
    [DataRow("maxTurns", "Maximum turns")]
    public async Task ErrorOfTheServerStandsAtItsField(string field, string label)
    {
        await using var context = CreateContext();
        context.Api.StartLiveRun = (_, _) => throw TestData.Refused(field, "Not this.");
        var page = Render(context, isRun: true);
        await page.SetAsync(Count, "2");

        page.Click("Run");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(label).TextContent.Trim()));
        Assert.AreEqual("true", page.GetInput(label).GetAttribute("aria-invalid"));
    }

    /// <summary>The longest episode has 100,000 steps of all actors. The error goes when any part of the sum changes.</summary>
    [TestMethod]
    public async Task SumOfTheStepsIsAnErrorOfTheTurns()
    {
        await using var context = CreateContext();
        var page = Render(context, isRun: true);
        await page.SetAsync("Maximum turns", "1000");
        await page.SetAsync(Count, "50");
        await page.SetAsync(Distance, "1");

        page.WaitForAssertion(() => Assert.AreEqual(
            "At most 970: all actors together can make 100,000 steps.",
            page.GetDescription("Maximum turns").TextContent.Trim()));
        page.Click("Run");
        Assert.IsEmpty(sent);

        await page.SetAsync(Count, "48");
        page.WaitForAssertion(() => Assert.AreEqual("false", page.GetInput("Maximum turns").GetAttribute("aria-invalid")));
        await page.SetAsync(Speed, "3");
        page.WaitForAssertion(() => Assert.AreEqual("true", page.GetInput("Maximum turns").GetAttribute("aria-invalid")));
        await page.SetAsync(Speed, "2");
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    [TestMethod]
    public async Task PresetFillsBothSidesAndIsSavedWithThem()
    {
        await using var context = CreateContext();
        presets[0] = presets[0] with
        {
            Brain = "GoRight",
            Enemies = new EnemiesDto
            {
                Way = "FixedNumber", Value = null, Count = 4, Distance = 6, Speed = 1, VisionRadius = 9, Brain = "Random",
            },
        };
        SavePresetDto? saved = null;
        context.Api.SavePreset = (preset, _) =>
        {
            saved = preset;
            throw TestData.Refused("name", "Enough for this test.");
        };
        var page = Render(context, isRun: false);
        page.WaitForAssertion(() => Assert.AreEqual("4", page.GetValue(Count)));
        Assert.AreEqual(("Go right", "Random", "6"), (page.GetValue("Brain"), page.GetValue(Brain), page.GetValue(Distance)));
        Assert.AreEqual("Default", page.GetValue("Preset"));

        await page.SetAsync(Speed, "2");
        Assert.AreNotEqual("Default", page.GetValue("Preset"));
        page.Click("Save as preset");
        await page.WaitForElement(".mud-dialog input").ChangeAsync("Mine");
        page.ClickDialog("Save");

        page.WaitForAssertion(() => Assert.IsNotNull(saved));
        Assert.AreEqual("GoRight", saved!.Brain);
        Assert.AreEqual(
            new EnemySettingsDto { Count = 4, Distance = 6, Speed = 2, VisionRadius = 9, Brain = "Random" }, saved.Enemies);
    }

    [TestMethod]
    public void StartedLiveRunHasTheEnemiesOfTheForm()
    {
        var form = new EpisodeForm(TestData.Options);
        form.Settings.EnemyValue = 3;
        var start = new StartLiveRunDto
        {
            Width = 10, Height = 10, BlockSharePercent = 20, MaxTurns = 100, ActorSpeed = 3, VisionRadius = 5,
            Brain = "Random", Enemies = form.Settings.ToEnemies(),
        };

        var state = ShownLiveRun.CreateState(start, new LiveRunStartedDto(Guid.NewGuid(), 77), modelName: null, enemyModelName: null);

        Assert.AreEqual(TestData.NoEnemies with { Count = 3 }, state.Enemies);
        Assert.Contains(" · 3 enemies: distance at least 5, speed 2, vision 5 cells, Chaser · seed 77", LiveRunTexts.GetSettings(state));
        var progress = ShownLiveRun.GetProgress(state with
        {
            State = LiveRunStates.Completed, Steps = 1, AllSteps = 3, Turns = 1, Outcome = "Caught", CaughtBy = 2,
        });
        Assert.AreEqual(
            "Host has played 3 steps of all actors, caught by enemy 2", LiveRunTexts.GetProgress(progress, hasEnemies: true));
    }

    /// <summary>Spec 0021, AC-32.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task NumberFollowsTheWayTheValueAndTheSize(bool isRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isRun);
        await page.SetAsync(Count, "3");
        AssertNumber("= 3");
        await page.SetAsync("Width", "30");
        await page.SetAsync("Height", "30");
        AssertNumber("= 3");
        await page.ChooseWayAsync(EnemyWay.Per10x10BySide);
        AssertNumber("= 9");
        await page.ChooseWayAsync(EnemyWay.PercentOfCells);
        AssertNumber("= 27");

        await page.SetAsync("Width", "60");
        AssertNumber("= 54");
        page.WaitForAssertion(() => Assert.AreEqual(
            "Gives 54 enemies on a map with 60x30, but at most 50 are possible. The largest value there is 2.8.",
            page.GetDescription(Count).TextContent.Trim()));
        await page.SetAsync("Width", "30");

        await page.SetAsync(Count, "1.5");
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        page.WaitForAssertion(() => Assert.AreEqual("Must be a whole number.", page.GetDescription(Count).TextContent.Trim()));
        Assert.AreEqual("1.5", page.GetValue(Count));
        AssertNumber("= —");
        page.Click("Run");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        await page.ChooseWayAsync(EnemyWay.Per10x10BySide);
        AssertNumber("= 5");
        page.Click("Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(
            new EnemySettingsDto
            {
                Way = "Per10x10BySide", Value = 1.5m, Distance = 5, Speed = 2, VisionRadius = 5, Brain = "Chaser",
            },
            sent[0].Enemies);

        void AssertNumber(string expected) => page.WaitForAssertion(
            () => Assert.AreEqual(expected, page.Find(".mud-input-adornment-text, .mud-input-adornment p").TextContent.Trim()));
    }

    /// <summary>Spec 0023, AC-9 and AC-11: the limit follows the size, the distance and the block share at once.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RoomOnTheMapIsShownAndMoreEnemiesAreAnError(bool isRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isRun);
        AssertText("at most 44");
        Assert.IsFalse(page.IsHintOnlyWithFocus(Count));
        await page.SetAsync(Count, "44");
        AssertText("at most 44");
        await page.SetAsync(Distance, "9");
        AssertText("Gives 44 enemies on a map with 10x10, but at most 8 are possible. The largest value there is 8.");
        page.Click("Run");
        await context.AdvanceAsync(page, 1);
        Assert.IsEmpty(sent);

        await page.SetAsync(Count, "8");
        AssertText("at most 8");
        await page.SetAsync("Block share, %", "0");
        AssertText("at most 9");
        await page.SetAsync("Width", "9");
        AssertText("Gives 8 enemies on a map with 9x10, but no enemy fits there at the distance 9 from the hero.");
        await page.SetAsync(Count, "0");
        AssertText("no enemy fits");
        await page.SetAsync("Width", "10");
        await page.SetAsync("Block share, %", "20");
        await page.ChooseWayAsync(EnemyWay.PercentOfCells);
        AssertText("at most 8; 0 to 50, at most 2 decimals");
        await page.SetAsync(Count, "8.5");
        AssertText("Gives 9 enemies on a map with 10x10, but at most 8 are possible. The largest value there is 8.49.");

        void AssertText(string expected) =>
            page.WaitForAssertion(() => Assert.AreEqual(expected, page.GetDescription(Count).TextContent.Trim()));
    }

    /// <summary>Spec 0023: Simulation refuses the number with a code of its own.</summary>
    [TestMethod]
    [DataRow(true, EnemyWay.FixedNumber, "enemies.count")]
    [DataRow(true, EnemyWay.Per10x10BySide, "enemies.value")]
    [DataRow(false, EnemyWay.FixedNumber, "enemies.count")]
    [DataRow(false, EnemyWay.Per10x10BySide, "enemies.value")]
    public async Task RefusedNumberStandsAtItsFieldUntilTheRoomChanges(bool isRun, EnemyWay way, string field)
    {
        await using var context = CreateContext();
        context.Api.StartLiveRun = (_, _) => throw Refuse();
        context.Api.StartSeries = (_, _, _) => throw Refuse();
        var page = Render(context, isRun);
        await page.ChooseWayAsync(way);
        await page.SetAsync(Count, "2");

        page.Click("Run");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(Count).TextContent.Trim()));
        await page.SetAsync(Distance, "4");
        page.WaitForAssertion(() => Assert.AreEqual("false", page.GetInput(Count).GetAttribute("aria-invalid")));

        ApiException Refuse() => TestData.Refused(field, "Not this.", ErrorCodes.InvalidEpisodeSetup);
    }

    /// <inheritdoc cref="RefusedNumberStandsAtItsFieldUntilTheRoomChanges"/>
    [TestMethod]
    public async Task RefusedNumberOfAPresetStandsAtItsField()
    {
        await using var context = CreateContext();
        context.Api.SavePreset = (_, _) =>
            throw TestData.Refused("enemies.count", "Not this.", ErrorCodes.InvalidEpisodeSetup);
        var page = Render(context, isRun: false);
        await page.SetAsync(Count, "2");

        page.Click("Save as preset");
        await page.WaitForElement(".mud-dialog input").ChangeAsync("Mine");
        page.ClickDialog("Save");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(Count).TextContent.Trim()));
    }

    /// <summary>The way of the preset is not lost without enemies.</summary>
    [TestMethod]
    public void WayAndValueComeFromThePresetAndAreSentAlsoWithoutEnemies()
    {
        var form = new EpisodeForm(TestData.Options);
        Assert.AreEqual(EnemyWay.FixedNumber, form.Settings.EnemyWay);
        var preset = TestData.DefaultPreset with
        {
            Enemies = TestData.NoEnemies with { Way = "PercentOfCells", Value = 2.5m, Count = 3 },
        };
        form.Fill(preset);
        Assert.AreEqual((EnemyWay.PercentOfCells, 2.5m, 3), (form.Settings.EnemyWay, form.Settings.EnemyValue, form.EnemyCount));
        Assert.AreSame(preset, form.Preset);

        form.Settings.EnemyValue = 0;
        Assert.AreEqual(new EnemySettingsDto { Way = "PercentOfCells", Value = 0 }, form.ToPreset("Mine").Enemies);
    }

    /// <summary>A sent row of the batch is locked, so a new one is changed.</summary>
    private static void AddRowWhenSent(IRenderedComponent<MainLayout> page, bool isRun)
    {
        if (!isRun)
        {
            page.WaitForAssertion(() => Assert.Contains("Started as series", page.Markup));
            page.Click("Add a row");
        }
    }

    private static void AssertHasOthers(IRenderedComponent<MainLayout> page, bool isExpected)
    {
        foreach (var label in Others)
        {
            Assert.HasCount(isExpected ? 1 : 0, page.GetInputs(label), label);
        }
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([.. presets]);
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

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, bool isRun) =>
        isRun ? context.RenderPage<RunPage>() : context.RenderPage<StartSeriesPage>();
}
