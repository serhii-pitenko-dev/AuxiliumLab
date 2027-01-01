using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Series.Start;

/// <summary>Requirements 14, 15 and 20 of spec 0005.</summary>
[TestClass]
public sealed class StartSeriesPageTests
{
    private static readonly PresetDto Large = TestData.DefaultPreset with { Id = 2, Name = "Large", Width = 30, Height = 25 };

    private readonly List<(StartSeriesDto Series, string Key)> sent = [];
    private readonly List<PresetDto> presets = [TestData.DefaultPreset, Large];

    [TestMethod]
    public async Task RowsAreSentInTheirOrderWithOneSeedAndOwnKeys()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");
        Click(page, "Add a row");
        await SetAsync(GetRow(page, 0), "Episodes", "11");
        await SetAsync(GetRow(page, 1), "Episodes", "12");
        await SetAsync(GetRow(page, 2), "Episodes", "13");
        context.Api.StartSeries = (series, key, _) =>
        {
            sent.Add((series, key));
            return series.Episodes == 12
                ? throw TestData.Refused("episodes", "Not twelve.")
                : Task.FromResult(new SeriesStartedDto(series.Episodes!.Value, series.Seed!.Value));
        };

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(3, sent));
        CollectionAssert.AreEqual(new int?[] { 11, 12, 13 }, sent.Select(start => start.Series.Episodes).ToArray());
        Assert.HasCount(3, sent.Select(start => start.Key).Distinct().ToList());
        var seed = sent.Select(start => start.Series.Seed).Distinct().Single();
        Assert.IsNotNull(seed);
        Assert.AreEqual($"{seed}", GetValue(page, "Seed of all series"));
        page.WaitForAssertion(() => Assert.Contains("Started as series 11", GetRow(page, 0).Markup));
        Assert.Contains("Not twelve.", GetRow(page, 1).Markup);
        Assert.Contains("Started as series 13", GetRow(page, 2).Markup);
        Assert.IsTrue(IsDisabled(GetRow(page, 0), "Episodes"));
        Assert.IsFalse(IsDisabled(GetRow(page, 1), "Episodes"));

        // Only the corrected row is sent, as a new start with the same seed.
        await SetAsync(GetRow(page, 1), "Episodes", "14");
        Assert.DoesNotContain("Not twelve.", GetRow(page, 1).Markup);
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(4, sent));
        Assert.AreEqual(14, sent[3].Series.Episodes);
        Assert.AreEqual(seed, sent[3].Series.Seed);
        Assert.AreNotEqual(sent[1].Key, sent[3].Key);
        page.WaitForAssertion(() => Assert.IsTrue(GetButton(page, "Run").IsDisabled()));
    }

    [TestMethod]
    public async Task StartWithoutAnAnswerIsLockedAndSentAgainUnchanged()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");
        await SwitchAsync(page, "Record episodes", isOn: true);
        await SetAsync(page, "Steps from", "5");
        // The first try gets no answer, the others say that nothing changed.
        context.Api.StartSeries = (series, key, _) =>
        {
            sent.Add((series, key));
            throw sent.Count == 1 ? new ApiException(ApiException.NoAnswer) : TestData.NotReady();
        };

        Click(page, "Run");
        await AdvanceRetriesAsync(context, page, 4);

        page.WaitForAssertion(() => Assert.Contains("Could not confirm", GetRow(page, 0).Markup));
        Assert.HasCount(4, sent);
        Assert.HasCount(1, sent.Distinct().ToList());
        Assert.DoesNotContain("Could not confirm", GetRow(page, 1).Markup);
        Assert.IsTrue(IsDisabled(GetRow(page, 0), "Episodes"));
        Assert.Contains("the series can be in", GetRow(page, 0).Markup);
        // The message says the same as the row: this command can be sent again, other than the others.
        Assert.AreEqual($"Start series: {ErrorTexts.UnconfirmedStart}", context.History.Entries.First().Text);

        await SetAsync(page, "Steps from", "6");
        await SetAsync(page, "Seed of all series", "77");
        context.Api.StartSeries = (series, key, _) =>
        {
            sent.Add((series, key));
            return Task.FromResult(new SeriesStartedDto(16, series.Seed!.Value));
        };
        ClickIn(GetRow(page, 0), "Try again");

        page.WaitForAssertion(() => Assert.Contains("Started as series 16", GetRow(page, 0).Markup));
        Assert.HasCount(5, sent);
        Assert.AreEqual(sent[0], sent[4]);
        Assert.AreEqual(5, sent[4].Series.Recording!.StepsFrom);
    }

    [TestMethod]
    public async Task RunLeavesARowThatIsNotConfirmedAlone()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");
        context.Api.StartSeries = (_, _, _) => throw TestData.Lost();
        Click(page, "Run");
        await AdvanceRetriesAsync(context, page, 4);
        page.WaitForAssertion(() => Assert.Contains("Could not confirm", GetRow(page, 0).Markup));

        StartAll(context);
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains("Started as series", GetRow(page, 1).Markup));
        Assert.HasCount(1, sent);
        Assert.Contains("Could not confirm", GetRow(page, 0).Markup);

        ClickIn(GetRow(page, 0), "Remove");
        Assert.HasCount(1, page.FindComponents<BatchRowCard>());
    }

    /// <summary>Requirement 6. The common seed is drawn by the page, that of a row by Host.</summary>
    [TestMethod]
    public async Task SeedFieldsSayWhatIsPossible()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();

        Assert.AreEqual("e.g. 12345", GetInput(page, "Seed of all series").GetAttribute("placeholder"));
        Assert.Contains("Any whole number, up to 19 digits; empty: drawn at the first Run", page.Markup);

        await SwitchAsync(page, "Same seed for all", isOn: false);

        Assert.AreEqual("e.g. 12345", GetInput(GetRow(page, 0), "Seed").GetAttribute("placeholder"));
        Assert.Contains("Any whole number, up to 19 digits; empty: drawn by Host", GetRow(page, 0).Markup);
    }

    [TestMethod]
    public async Task DuplicateIsANewRowWithTheSameValues()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        await SetAsync(GetRow(page, 0), "Width", "44");
        await SetAsync(GetRow(page, 0), "Threads", "3");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));

        ClickIn(GetRow(page, 0), "Duplicate");
        await SetAsync(GetRow(page, 1), "Height", "45");
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.AreEqual(sent[0].Series with { Height = 45 }, sent[1].Series);
        Assert.AreNotEqual(sent[0].Key, sent[1].Key);
        Assert.AreEqual("10", GetValue(GetRow(page, 0), "Height"));
    }

    [TestMethod]
    [DataRow("-9223372036854775808", long.MinValue)]
    [DataRow("9223372036854775807", long.MaxValue)]
    public async Task SeedsKeepAllTheirBits(string text, long expected)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();

        await SetAsync(page, "Seed of all series", text);
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));

        ClickIn(GetRow(page, 0), "Duplicate");
        await SwitchAsync(page, "Same seed for all", isOn: false);
        await SetAsync(GetRow(page, 1), "Seed", text);
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.AreEqual(expected, sent[0].Series.Seed);
        Assert.AreEqual(expected, sent[1].Series.Seed);
    }

    [TestMethod]
    public async Task RowWithoutASeedOfItsOwnLetsHostDrawIt()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Same seed for all", isOn: false);

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.IsNull(sent[0].Series.Seed);
        Assert.IsNull(sent[0].Series.Recording);
        Assert.IsNull(sent[0].Series.Threads);
        Assert.AreEqual(100, sent[0].Series.Episodes);
    }

    [TestMethod]
    public async Task EmptyMaximumSendsTheDefault()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);

        await SetAsync(page, "Maximum recordings", "");
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(new RecordingSettingsDto { Maximum = 100, WithProbabilities = false }, sent[0].Series.Recording);
    }

    [TestMethod]
    public async Task ProbabilitiesAreSentWithEverySeriesAndOnlyWhenItRecords()
    {
        const string label = "Record move probabilities";
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");
        Assert.DoesNotContain(label, page.Markup);
        await SwitchAsync(page, "Record episodes", isOn: true);
        await SwitchAsync(page, label, isOn: true);

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.IsTrue(sent.All(start => start.Series.Recording!.WithProbabilities == true));

        await SwitchAsync(page, "Record episodes", isOn: false);
        Assert.DoesNotContain(label, page.FindComponent<BatchSettings>().Markup);
        Click(page, "Add a row");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(3, sent));
        Assert.IsNull(sent[2].Series.Recording);
    }

    [TestMethod]
    [DataRow("Width", "151", "Must be 2 to 150.")]
    [DataRow("Height", "", "Must be 2 to 100.")]
    [DataRow("Threads", "25", "Must be 1 to 24.")]
    [DataRow("Episodes", "many", "Not a valid number")]
    public async Task WrongFieldShowsItsErrorAndNothingIsSent(string label, string value, string error)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");

        await SetAsync(GetRow(page, 1), label, value);
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains(error, GetRow(page, 1).Markup));
        Assert.IsEmpty(sent);

        await SetAsync(GetRow(page, 1), label, "5");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(2, sent));
    }

    [TestMethod]
    public async Task ErrorOfTheRecordingBelongsToTheWholeBatch()
    {
        await using var context = CreateContext();
        context.Api.StartSeries = (_, _, _) => throw TestData.Refused("recording.stepsTo", "Too far.");
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);
        await SetAsync(page, "Steps to", "7");

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains("Too far.", page.FindComponent<BatchSettings>().Markup));
        Assert.DoesNotContain("Too far.", GetRow(page, 0).Markup);

        await SetAsync(page, "Steps to", "8");
        Assert.DoesNotContain("Too far.", page.FindComponent<BatchSettings>().Markup);
    }

    [TestMethod]
    public async Task ContradictionGoesAwayWhenTheOtherEndIsCorrected()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);

        await SetAsync(page, "Steps to", "7");
        await SetAsync(page, "Steps from", "8");
        Assert.Contains("Must not be greater than the other end.", page.Markup);

        await SetAsync(page, "Steps to", "8");
        Assert.DoesNotContain("Must not be greater than the other end.", page.Markup);
    }

    [TestMethod]
    public async Task FormStartsWithThePresetDefault()
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => Presets(TestData.DefaultPreset with { Width = 33 }, Large);

        var page = context.RenderPage<StartSeriesPage>();

        Assert.AreEqual("33", GetValue(GetRow(page, 0), "Width"));
        Assert.AreEqual("Default", GetValue(GetRow(page, 0), "Preset"));

        Click(page, "Add a row");
        Assert.AreEqual("33", GetValue(GetRow(page, 1), "Width"));
    }

    [TestMethod]
    public async Task WithoutADatabaseTheFormStartsWithTheDefaults()
    {
        await using var context = CreateContext();
        StartAll(context);
        context.Api.Presets = _ => throw TestData.NotReady();

        var page = context.RenderPage<StartSeriesPage>();

        Assert.Contains("Presets are not available", GetRow(page, 0).Markup);
        Assert.IsTrue(IsDisabled(GetRow(page, 0), "Preset"));
        Assert.AreEqual("10", GetValue(GetRow(page, 0), "Width"));
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    [TestMethod]
    public async Task LatePresetsDoNotTouchAChangedRow()
    {
        await using var context = CreateContext();
        var answer = new TaskCompletionSource<IReadOnlyList<PresetDto>>();
        context.Api.Presets = _ => answer.Task;
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");
        await SetAsync(GetRow(page, 1), "Height", "12");

        await page.InvokeAsync(() => answer.SetResult([TestData.DefaultPreset with { Width = 33 }]));

        page.WaitForAssertion(() => Assert.AreEqual("33", GetValue(GetRow(page, 0), "Width")));
        Assert.AreEqual("10", GetValue(GetRow(page, 1), "Width"));
    }

    [TestMethod]
    public async Task NothingCanBeSentBeforeTheOptionsAreRead()
    {
        await using var context = CreateContext();
        var answer = new TaskCompletionSource<OptionsDto>();
        context.Api.Options = _ => answer.Task;

        var page = context.RenderPage<StartSeriesPage>();
        Assert.IsTrue(GetButton(page, "Run").IsDisabled());

        await page.InvokeAsync(() => answer.SetResult(TestData.Options));
        page.WaitForAssertion(() => Assert.IsFalse(GetButton(page, "Run").IsDisabled()));
    }

    [TestMethod]
    public async Task ChosenPresetFillsTheFieldsAndIsSavedUnderANewName()
    {
        await using var context = CreateContext();
        var saved = new List<SavePresetDto>();
        context.Api.SavePreset = (preset, _) =>
        {
            saved.Add(preset);
            if (preset.Name == "large")
            {
                throw new ApiException(ErrorCodes.PresetNameTaken, 409);
            }

            presets.Add(Large with { Id = 3, Name = preset.Name!, Width = 31 });
            return Task.FromResult(presets[^1]);
        };
        var page = context.RenderPage<StartSeriesPage>();

        await ChooseAsync(page, 0, Large);
        Assert.AreEqual("30", GetValue(GetRow(page, 0), "Width"));
        Assert.AreEqual("25", GetValue(GetRow(page, 0), "Height"));
        await SetAsync(GetRow(page, 0), "Width", "31");
        Assert.AreEqual("", GetValue(GetRow(page, 0), "Preset") ?? "");

        ClickIn(GetRow(page, 0), "Save as preset");
        await page.WaitForElement(".mud-dialog input").ChangeAsync("large");
        ClickDialog(page, "Save");
        page.WaitForAssertion(() =>
            Assert.Contains(ErrorTexts.Get(ErrorCodes.PresetNameTaken), page.Find(".mud-dialog").TextContent));
        await page.Find(".mud-dialog input").ChangeAsync("Larger");
        ClickDialog(page, "Save");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.AreEqual(
            new SavePresetDto
            {
                Name = "Larger",
                Width = 31,
                Height = 25,
                BlockSharePercent = 20,
                MaxTurns = 100,
                ActorSpeed = 3,
                VisionRadius = 5,
                Brain = "Random",
            },
            saved[^1]);
        Assert.AreEqual("Larger", GetValue(GetRow(page, 0), "Preset"));
        Assert.IsGreaterThan(1, context.Api.Calls.Count(call => call == "presets"));
    }

    /// <summary>The same settings with both brains: this is how they are compared.</summary>
    [TestMethod]
    public async Task ChosenBrainOfEveryRowIsSent()
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        ClickIn(GetRow(page, 0), "Duplicate");

        Assert.AreSequenceEqual(
            [UiTestContext.RandomInList, UiTestContext.GoRightInList], UiTestContext.ChooseBrain(page, GetRow(page, 0), "GoRight"));
        Assert.AreSequenceEqual(
            [UiTestContext.RandomInList, UiTestContext.GoRightInList], UiTestContext.ChooseBrain(page, GetRow(page, 1), "GoRight"));
        UiTestContext.ChooseBrain(page, GetRow(page, 1), "Random");
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.AreSequenceEqual(["GoRight", "Random"], sent.Select(start => start.Series.Brain));
        Assert.AreEqual(sent[0].Series with { Brain = "Random" }, sent[1].Series);
    }

    [TestMethod]
    [DataRow("-1", -1)]
    [DataRow("0", 0)]
    [DataRow("100", 100)]
    public async Task VisionRadiusOfTheRowIsSent(string text, int radius)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        Assert.Contains("-1 to 100, -1: the whole map", GetRow(page, 0).Markup);
        Click(page, "Add a row");
        await SetAsync(GetRow(page, 1), "Vision radius", text);

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(2, sent));
        Assert.AreSequenceEqual([5, radius], sent.Select(start => start.Series.VisionRadius));
    }

    /// <summary>The limits are those that Host has given, not numbers of the UI.</summary>
    [TestMethod]
    [DataRow("-2", "Must be -1 to 9.")]
    [DataRow("10", "Must be -1 to 9.")]
    [DataRow("", "Must be -1 to 9.")]
    public async Task VisionRadiusIsCheckedAgainstTheOptions(string text, string error)
    {
        await using var context = CreateContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options with { VisionRadius = new LimitsDto(-1, 9, 5) });
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();

        await SetAsync(GetRow(page, 0), "Vision radius", text);
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains(error, GetRow(page, 0).Markup));
        Assert.IsEmpty(sent);
        await SetAsync(GetRow(page, 0), "Vision radius", "9");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(0)]
    [DataRow(8)]
    public async Task VisionRadiusOfThePresetFillsItsField(int radius)
    {
        await using var context = CreateContext();
        StartAll(context);
        var preset = Large with { VisionRadius = radius };
        context.Api.Presets = _ => Presets(TestData.DefaultPreset, preset);
        var page = context.RenderPage<StartSeriesPage>();

        await ChooseAsync(page, 0, preset);

        Assert.AreEqual($"{radius}", GetValue(GetRow(page, 0), "Vision radius"));
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(radius, sent[0].Series.VisionRadius);
    }

    [TestMethod]
    public async Task ErrorOfAPresetNameIsShownUnderIt()
    {
        await using var context = CreateContext();
        context.Api.SavePreset = (_, _) => throw TestData.Refused("name", "Too long.");
        var page = context.RenderPage<StartSeriesPage>();

        ClickIn(GetRow(page, 0), "Save as preset");
        await page.WaitForElement(".mud-dialog input").ChangeAsync("a");
        ClickDialog(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Too long.", page.Find(".mud-dialog").TextContent));
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    public async Task PresetOutsideTheLimitsShowsTheErrorOfItsField()
    {
        await using var context = CreateContext();
        StartAll(context);
        context.Api.Presets = _ => Presets(TestData.DefaultPreset, Large with { Width = 200 });
        var page = context.RenderPage<StartSeriesPage>();

        await ChooseAsync(page, 0, Large with { Width = 200 });

        page.WaitForAssertion(() => Assert.Contains("Must be 2 to 150.", GetRow(page, 0).Markup));
        Assert.AreEqual("200", GetValue(GetRow(page, 0), "Width"));
        Click(page, "Run");
        ClickIn(GetRow(page, 0), "Save as preset");
        Assert.IsEmpty(sent);
        Assert.IsEmpty(page.FindAll(".mud-dialog"));
    }

    /// <summary>AC-3 of spec 0010.</summary>
    [TestMethod]
    [DataRow("Outcome", null)]
    [DataRow("Steps from", "1 to 100,000, of the hero")]
    [DataRow("Steps to", "1 to 100,000, of the hero")]
    [DataRow("Path / shortest from", "1 to 1,000, at most 2 decimals")]
    [DataRow("Path / shortest to", "1 to 1,000, at most 2 decimals")]
    [DataRow("Maximum recordings", "1 to 1,000, empty: 100")]
    public async Task FieldOfTheRecordingIsCompactWithItsFullLabel(string label, string? hint)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);

        Assert.AreEqual(label, GetInput(page, label).GetAttribute("aria-label"));
        Assert.AreEqual(label, page.GetHelp(label).Setting.Label);
        if (hint is not null)
        {
            Assert.AreEqual(hint, page.GetDescription(label).TextContent.Trim());
            Assert.IsTrue(page.IsHintOnlyWithFocus(label));
        }
    }

    [TestMethod]
    [DataRow("Path / shortest from")]
    [DataRow("Path / shortest to")]
    public async Task LockedPathAlwaysSaysWhy(string label)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);
        Assert.IsFalse(IsDisabled(page, label));

        await ChooseOutcomeAsync(page, EpisodeOutcomes.TurnLimitReached);

        page.WaitForAssertion(() => Assert.IsTrue(IsDisabled(page, label)));
        Assert.AreEqual("Only when the exit is reached", page.GetDescription(label).TextContent.Trim());
        Assert.IsFalse(page.IsHintOnlyWithFocus(label));

        await ChooseOutcomeAsync(page, EpisodeOutcomes.ExitReached);
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, label)));
        Assert.IsTrue(page.IsHintOnlyWithFocus(label));
    }

    [TestMethod]
    [DataRow("pathFrom", "Path / shortest from")]
    [DataRow("maximum", "Maximum recordings")]
    [DataRow("outcome", "Outcome")]
    public async Task ErrorOfTheServerIsShownAtItsFieldOfTheRecording(string field, string label)
    {
        await using var context = CreateContext();
        context.Api.StartSeries = (_, _, _) => throw TestData.Refused($"recording.{field}", "Not this.");
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.AreEqual("Not this.", page.GetDescription(label).TextContent.Trim()));
        Assert.AreEqual("Not this.", page.GetHelp(label).Note);
    }

    [TestMethod]
    [DataRow("1.5", "1.5", false)]
    [DataRow("1,5", "1,5", true)]
    public async Task CommaInAPathIsAnError(string text, string shown, bool isWrong)
    {
        await using var context = CreateContext();
        StartAll(context);
        var page = context.RenderPage<StartSeriesPage>();
        await SwitchAsync(page, "Record episodes", isOn: true);

        await SetAsync(page, "Path / shortest from", text);
        Click(page, "Run");

        Assert.AreEqual(shown, GetValue(page, "Path / shortest from"));
        Assert.AreEqual(isWrong, page.Markup.Contains("Not a valid number", StringComparison.Ordinal));
        Assert.HasCount(isWrong ? 0 : 1, sent);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task PresetIsDeletedOnlyAfterTheConfirmation(bool isConfirmed)
    {
        await using var context = CreateContext();
        context.Api.DeletePreset = _ =>
        {
            presets.Remove(Large);
            return Task.CompletedTask;
        };
        var page = context.RenderPage<StartSeriesPage>();
        await ChooseAsync(page, 0, Large);

        page.OpenPresets(GetRow(page, 0));
        page.Click("Delete preset Large");
        page.WaitForElement(".mud-dialog");
        ClickDialog(page, isConfirmed ? "Delete preset" : "Back");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.AreEqual(isConfirmed, context.Api.Calls.Contains("delete preset 2"));
        Assert.AreEqual(isConfirmed ? "" : "Large", GetValue(GetRow(page, 0), "Preset") ?? "");
        Assert.AreEqual("30", GetValue(GetRow(page, 0), "Width"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LeavingAsksWhileARowIsNotConfirmed(bool isConfirmed)
    {
        await using var context = CreateContext();
        var navigation = context.Services.GetRequiredService<NavigationManager>();
        var page = context.RenderPage<StartSeriesPage>();
        Assert.IsFalse(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        context.Api.StartSeries = (_, _, _) => throw TestData.Lost();
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.IsTrue(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation));
        await AdvanceRetriesAsync(context, page, 4);
        page.WaitForAssertion(() => Assert.Contains("Could not confirm", GetRow(page, 0).Markup));
        Assert.IsTrue(page.FindComponent<NavigationLock>().Instance.ConfirmExternalNavigation);

        await page.InvokeAsync(() => navigation.NavigateTo(Routes.Executions));
        page.WaitForElement(".mud-dialog");
        ClickDialog(page, isConfirmed ? "Leave" : "Back");

        if (!isConfirmed)
        {
            page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        }

        // Neither LocationChanged nor, after leaving, the closed dialog: the test double can raise the event on another thread.
        // There the provider of the dialogs of MudBlazor throws, and sometimes loses the drawing that takes the dialog away.
        var history = ((BunitNavigationManager)navigation).History;
        Assert.IsTrue(SpinWait.SpinUntil(() => history.Count == 1, TimeSpan.FromSeconds(30)));
        Assert.AreEqual(isConfirmed ? NavigationState.Succeeded : NavigationState.Prevented, history.Single().State);
    }

    [TestMethod]
    public async Task FieldsAreDisabledWhileTheBatchIsSent()
    {
        await using var context = CreateContext();
        var answer = new TaskCompletionSource<SeriesStartedDto>();
        context.Api.StartSeries = (_, _, _) => answer.Task;
        var page = context.RenderPage<StartSeriesPage>();
        Click(page, "Add a row");

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.IsTrue(page.FindAll(".mud-main-content input, .mud-main-content .mud-paper button")
            .All(element => element.IsDisabled())));
        Assert.IsTrue(page.FindComponents<BusyButton>().Single(button => button.Instance.Text == "Run").Instance.Busy);
        await page.InvokeAsync(() => answer.SetResult(new SeriesStartedDto(16, 1)));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Presets([.. presets]);
        return context;
    }

    private void StartAll(UiTestContext context) =>
        context.Api.StartSeries = (series, key, _) =>
        {
            sent.Add((series, key));
            return Task.FromResult(new SeriesStartedDto(sent.Count, series.Seed ?? 5));
        };

    private static Task<IReadOnlyList<PresetDto>> Presets(params PresetDto[] presets) =>
        Task.FromResult<IReadOnlyList<PresetDto>>(presets);

    /// <summary>Moves the clock over the waits between the tries of a start.</summary>
    private static async Task AdvanceRetriesAsync(UiTestContext context, IRenderedComponent<MainLayout> page, int tries)
    {
        for (var made = 1; made < tries; made++)
        {
            // A try renders nothing, so WaitForAssertion would not look again.
            Assert.IsTrue(SpinWait.SpinUntil(
                () => context.Api.Calls.Count(call => call.StartsWith("start ", StringComparison.Ordinal)) >= made,
                TimeSpan.FromSeconds(30)));
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(4)));
        }
    }

    private static IRenderedComponent<BatchRowCard> GetRow(IRenderedComponent<MainLayout> page, int index) =>
        page.FindComponents<BatchRowCard>()[index];

    private static Task ChooseAsync(IRenderedComponent<MainLayout> page, int row, PresetDto preset) =>
        page.InvokeAsync(() => GetRow(page, row).FindComponent<PresetField>().Instance.ValueChanged.InvokeAsync(preset));

    private static Task ChooseOutcomeAsync(IRenderedComponent<MainLayout> page, string outcome) =>
        page.InvokeAsync(() => page.FindComponent<BatchSettings>().FindComponent<MudSelect<string>>().Instance
            .ValueChanged.InvokeAsync(outcome));

    private static IElement GetInput<T>(IRenderedComponent<T> part, string label)
        where T : IComponent => part.GetInput(label);

    private static Task SetAsync<T>(IRenderedComponent<T> part, string label, string value)
        where T : IComponent => GetInput(part, label).ChangeAsync(value);

    private static string? GetValue<T>(IRenderedComponent<T> part, string label)
        where T : IComponent => GetInput(part, label).GetAttribute("value");

    private static bool IsDisabled<T>(IRenderedComponent<T> part, string label)
        where T : IComponent => GetInput(part, label).IsDisabled();

    private static Task SwitchAsync(IRenderedComponent<MainLayout> page, string label, bool isOn) =>
        page.FindComponents<MudSwitch<bool>>().Single(item => item.Instance.Label == label).Find("input").ChangeAsync(isOn);

    private static IElement GetButton<T>(IRenderedComponent<T> part, string text)
        where T : IComponent => part.GetButton(text);

    // Not the asynchronous Click: it waits for the end of the command.
    private static void Click(IRenderedComponent<MainLayout> page, string text) => GetButton(page, text).Click();

    private static void ClickIn(IRenderedComponent<BatchRowCard> row, string text) => GetButton(row, text).Click();

    private static void ClickDialog(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == text).Click();
}
