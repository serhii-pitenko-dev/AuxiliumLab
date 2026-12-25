using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Shell;
using AiSandBox.UI.Web.UnitTests.Features.Sandbox;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>
/// AC-3 of spec 0010, for every field of Run and Start series. The locked radius of a model is in
/// <see cref="ModelChoiceTests"/>, the fields of <i>Record episodes</i> are in the tests of Start series.
/// </summary>
[TestClass]
public sealed class CompactFieldsTests
{
    private const string Speed = "Steps per second";
    private const string Pause = "Pause between turns, s";

    [TestMethod]
    [DataRow(true, "Width", "2 to 150", "151", "Must be 2 to 150.")]
    [DataRow(true, "Height", "2 to 100", "1", "Must be 2 to 100.")]
    [DataRow(true, "Block share, %", "0 to 90", "91", "Must be 0 to 90.")]
    [DataRow(true, "Maximum turns", "1 to 10,000", "", "Must be 1 to 10,000.")]
    [DataRow(true, "Actor speed, steps per turn", "1 to 10", "11", "Must be 1 to 10.")]
    [DataRow(true, "Vision radius", "-1 to 100, -1: the whole map", "-2", "Must be -1 to 100.")]
    [DataRow(true, "Seed", "Any whole number, up to 19 digits; empty: drawn by Host", "many", "Not a valid number")]
    [DataRow(true, Speed, "1 to 50", "51", "Must be 1 to 50.")]
    [DataRow(true, Pause, "0 to 10, at most 1 decimal", "10.5", "Must be 0 to 10.")]
    [DataRow(true, Pause, "0 to 10, at most 1 decimal", "0.25", "Must have at most 1 decimal.")]
    [DataRow(false, "Width", "2 to 150", "151", "Must be 2 to 150.")]
    [DataRow(false, "Height", "2 to 100", "1", "Must be 2 to 100.")]
    [DataRow(false, "Block share, %", "0 to 90", "91", "Must be 0 to 90.")]
    [DataRow(false, "Maximum turns", "1 to 10,000", "", "Must be 1 to 10,000.")]
    [DataRow(false, "Actor speed, steps per turn", "1 to 10", "11", "Must be 1 to 10.")]
    [DataRow(false, "Vision radius", "-1 to 100, -1: the whole map", "-2", "Must be -1 to 100.")]
    [DataRow(false, "Episodes", "1 to 1,000,000", "0", "Must be 1 to 1,000,000.")]
    [DataRow(false, "Threads", "1 to 24, empty: as in appsettings.json, now 12", "25", "Must be 1 to 24.")]
    [DataRow(false, "Seed of all series", "Any whole number, up to 19 digits; empty: drawn at the first Run", "many", "Not a valid number")]
    public async Task RangeIsShownOnlyWithTheFocusAndAnErrorAlways(
        bool isRun, string label, string range, string wrong, string error)
    {
        await using var context = CreateContext();
        var page = Render(context, isRun);
        Assert.AreEqual(range, page.GetDescription(label).TextContent.Trim());
        Assert.IsTrue(page.IsHintOnlyWithFocus(label));

        await (label is Speed or Pause ? page.GetInput(label).InputAsync(wrong) : page.GetInput(label).ChangeAsync(wrong));

        page.WaitForAssertion(() => Assert.AreEqual("true", page.GetInput(label).GetAttribute("aria-invalid")));
        Assert.StartsWith(error, GetTextUnder(page, label).TextContent.Trim());
        AssertErrorIsShown(page, label);
    }

    [TestMethod]
    [DataRow(true, "width", "Width")]
    [DataRow(true, "height", "Height")]
    [DataRow(true, "blockSharePercent", "Block share, %")]
    [DataRow(true, "maxTurns", "Maximum turns")]
    [DataRow(true, "actorSpeed", "Actor speed, steps per turn")]
    [DataRow(true, "visionRadius", "Vision radius")]
    [DataRow(true, "brain", "Brain")]
    [DataRow(false, "width", "Width")]
    [DataRow(false, "height", "Height")]
    [DataRow(false, "blockSharePercent", "Block share, %")]
    [DataRow(false, "maxTurns", "Maximum turns")]
    [DataRow(false, "actorSpeed", "Actor speed, steps per turn")]
    [DataRow(false, "visionRadius", "Vision radius")]
    [DataRow(false, "brain", "Brain")]
    [DataRow(false, "episodes", "Episodes")]
    [DataRow(false, "threads", "Threads")]
    public async Task ErrorOfTheServerIsAlwaysShownAtItsField(bool isRun, string field, string label)
    {
        await using var context = CreateContext();
        context.Api.StartLiveRun = (_, _) => throw TestData.Refused(field, "Not this.");
        context.Api.StartSeries = (_, _, _) => throw TestData.Refused(field, "Not this.");
        var page = Render(context, isRun);

        page.Click("Run");

        page.WaitForAssertion(() => Assert.StartsWith("Not this.", page.GetDescription(label).TextContent.Trim()));
        AssertErrorIsShown(page, label);
        Assert.Contains("Not this.", page.GetInput(label).Closest("[title]")!.GetAttribute("title")!);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task WithoutADatabaseTheReasonIsThereWithoutTheFocus(bool isRun)
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => throw TestData.NotReady();
        context.Api.Models = _ => throw TestData.NotReady();
        var page = Render(context, isRun);

        page.WaitForAssertion(() =>
            Assert.StartsWith("Presets are not available", page.GetDescription("Preset").TextContent.Trim()));
        Assert.IsTrue(page.GetInput("Preset").IsDisabled());
        Assert.IsFalse(page.IsHintOnlyWithFocus("Preset"));
        Assert.StartsWith("Trained models are not available", page.GetDescription("Brain").TextContent.Trim());
        Assert.IsFalse(page.IsHintOnlyWithFocus("Brain"));
    }

    [TestMethod]
    [DataRow(Speed)]
    [DataRow(Pause)]
    public async Task PaceSaysWhyItIsLocked(string label)
    {
        await using var context = CreateContext();
        var page = Render(context, isRun: true);
        Assert.IsTrue(page.IsHintOnlyWithFocus(label));

        await page.FindAll("label").Single(item => item.TextContent.Trim() == "As fast as possible")
            .QuerySelector("input")!.ChangeAsync(true);

        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput(label).IsDisabled()));
        Assert.AreEqual("Not used: as fast as possible", page.GetDescription(label).TextContent.Trim());
        Assert.IsFalse(page.IsHintOnlyWithFocus(label));
    }

    /// <summary>Whatever is on the page, with a player and with the fields that a switch brings: nothing is without a name.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task EveryFieldAndButtonHasANameForScreenReaders(bool isRun)
    {
        await using var context = CreateContext();
        var page = Render(context, isRun);
        if (isRun)
        {
            page.Click("Run");
            page.WaitForAssertion(() => Assert.HasCount(1, page.FindComponents<EpisodePlayerView>()));
        }
        else
        {
            page.Click("Add a row");
            await SwitchAsync("Same seed for all", isOn: false);
            await SwitchAsync("Record episodes", isOn: true);
            page.WaitForAssertion(() => Assert.HasCount(2, page.GetInputs("Seed")));
        }

        var fields = page.FindAll(".mud-main-content input:not([type=hidden])");
        Assert.IsGreaterThan(isRun ? 14 : 24, fields.Count);
        foreach (var field in fields)
        {
            var name = field.GetAttribute("aria-label")
                ?? field.Closest("label")?.TextContent.Trim()
                ?? page.FindAll("label").FirstOrDefault(label => label.GetAttribute("for") == field.Id)?.TextContent.Trim();
            Assert.IsFalse(string.IsNullOrEmpty(name), field.OuterHtml);
        }

        // The small arrows of a number field cannot be reached with the keyboard: the arrow keys do the same.
        foreach (var button in page.FindAll(".mud-main-content button:not([tabindex='-1']):not([aria-hidden=true])"))
        {
            Assert.IsFalse(
                string.IsNullOrEmpty(button.GetAttribute("aria-label") ?? button.TextContent.Trim()), button.OuterHtml);
        }

        Task SwitchAsync(string label, bool isOn) => page.FindAll("label").Single(item => item.TextContent.Trim() == label)
            .QuerySelector("input")!.ChangeAsync(isOn);
    }

    private static UiTestContext CreateContext()
    {
        var episode = new TestEpisode(40);
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.StartLiveRun = (_, _) => Task.FromResult(new LiveRunStartedDto(Guid.NewGuid(), 77));
        context.Api.LiveRun = (_, token) => TestData.NeverAsync<LiveRunDto>(token);
        context.Api.Steps = (from, take, _) => Task.FromResult(episode.GetSteps(from, take));
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step));
        return context;
    }

    private static IRenderedComponent<MainLayout> Render(UiTestContext context, bool isRun) =>
        isRun ? context.RenderPage<RunPage>() : context.RenderPage<StartSeriesPage>();

    /// <summary>MudBlazor shows the text under a field without the focus only when the whole field is marked as wrong.</summary>
    private static void AssertErrorIsShown(IRenderedComponent<MainLayout> page, string label)
    {
        var text = GetTextUnder(page, label);
        Assert.IsNotNull(text.Closest(".mud-input-control.mud-input-error"), text.OuterHtml);
    }

    /// <summary>What is seen there. A text that is no number has no connection to its field, so it is not found by that.</summary>
    private static IElement GetTextUnder(IRenderedComponent<MainLayout> page, string label) =>
        page.GetInput(label).Closest(".compact-field")!.QuerySelector(".mud-input-helper-text")!;
}
