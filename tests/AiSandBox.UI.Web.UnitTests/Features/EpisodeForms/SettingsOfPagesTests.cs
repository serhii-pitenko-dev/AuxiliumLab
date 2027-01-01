using System.Text.RegularExpressions;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Start;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>
/// Spec 0021, AC-40 and AC-53: all settings of a page with everything switched on. A new field, switch or column that is not in
/// these lists, or has no text, fails.
/// </summary>
[TestClass]
public sealed partial class SettingsOfPagesTests
{
    private static readonly SettingText[] Enemies =
    [
        SettingTexts.EnemyWay, SettingTexts.EnemyValue, SettingTexts.EnemyDistance, SettingTexts.EnemySpeed,
        SettingTexts.EnemyVisionRadius, SettingTexts.EnemyBrain,
    ];

    /// <summary>Of an episode, without who plays the enemies and without the seed.</summary>
    private static readonly SettingText[] Episode =
    [
        SettingTexts.Preset, SettingTexts.Brain, SettingTexts.Width, SettingTexts.Height, SettingTexts.BlockShare, SettingTexts.MaxTurns,
        SettingTexts.HeroSpeed, SettingTexts.VisionRadius, .. Enemies,
    ];

    private static readonly SettingText[] Training =
    [
        SettingTexts.Name, SettingTexts.KeepName, SettingTexts.Learns, SettingTexts.BlockShare, SettingTexts.HeroSpeed,
        SettingTexts.VisionRadius, SettingTexts.Seed, .. Enemies.Where(setting => setting != SettingTexts.EnemyBrain),
        SettingTexts.ProposalWidth, SettingTexts.ProposalHeight, SettingTexts.EpisodesPerStage, .. EveryStage,
    ];

    private static readonly SettingText[] RewardsOfHero =
        [SettingTexts.ExitReward, SettingTexts.CaughtPenalty, SettingTexts.Penalty, SettingTexts.WallPenalty];

    private static readonly SettingText[] RewardsOfEnemies =
    [
        SettingTexts.CatchReward, SettingTexts.CatchBonus, SettingTexts.ExitPenalty, SettingTexts.EnemyPenalty,
        SettingTexts.EnemyWallPenalty,
    ];

    private static SettingText[] EveryStage =>
    [
        SettingTexts.StageWidth with { Label = "Width of stage #" }, SettingTexts.StageHeight with { Label = "Height of stage #" },
        SettingTexts.StageEpisodes with { Label = "Episodes of stage #" }, SettingTexts.StageMaxTurns with { Label = "Turns of stage #" },
        SettingTexts.StageEnemies with { Label = "Enemies of stage #" }, SettingTexts.SeveralVariants,
    ];

    private static SettingText WithEnemies => SettingTexts.StageWithEnemies with { Label = "Stage # with enemies" };

    [TestMethod]
    [DataRow("Hero")]
    [DataRow("Enemies")]
    [DataRow("BothInTurns")]
    [DataRow("BothAtOnce")]
    public async Task EverySettingOfNewTrainingHasItsText(string mode)
    {
        await using var context = CreateContext();
        var page = await RenderNewTrainingAsync(context, mode);

        SettingText[] expected = mode switch
        {
            "Hero" => [.. Training, SettingTexts.EnemyBrain, .. RewardsOfHero, GetThreshold("found exits"), WithEnemies],
            "Enemies" => [.. Training, SettingTexts.BrainOfHero, .. RewardsOfEnemies, GetThreshold("catches")],
            "BothInTurns" => [.. Training, SettingTexts.LearningsPerPhase, .. RewardsOfHero, .. RewardsOfEnemies],
            _ => [.. Training, .. RewardsOfHero, .. RewardsOfEnemies],
        };
        AssertSettings(page, expected);

        // With enemies a rollout has no fixed number of steps per game.
        SettingText[] columns =
        [
            SettingTexts.StageWidth, SettingTexts.StageHeight, SettingTexts.StageEpisodes, SettingTexts.StageMaxTurns,
            .. mode == "Hero" ? [SettingTexts.StageWithEnemies] : Array.Empty<SettingText>(), SettingTexts.StageEnemies,
            SettingTexts.StageLongestEpisode, SettingTexts.StagePenaltyPerStep, SettingTexts.StageGames,
        ];
        AssertColumns(page, mode.StartsWith("Both", StringComparison.Ordinal), columns);
    }

    /// <summary>Spec 0022: every setting that can vary is called like its field, with the same explanation.</summary>
    [TestMethod]
    [DataRow("Hero")]
    [DataRow("Enemies")]
    [DataRow("BothInTurns")]
    [DataRow("BothAtOnce")]
    public async Task VaryingSettingsAreCalledLikeTheirFields(string mode)
    {
        await using var context = CreateContext();
        var page = await RenderNewTrainingAsync(context, mode);
        var varying = TestData.Options.Training.Modes.Single(item => item.Learns == mode).WithEnemies!.VaryingSettings;

        foreach (var setting in varying)
        {
            var label = SettingTexts.GetVaryingLabel(setting);
            if (setting == VaryingSettings.ThresholdPercent)
            {
                // The field also says whose success it is.
                Assert.HasCount(1, page.FindAll($"input[aria-label^='{label} of ']"), setting);
                continue;
            }

            Assert.AreEqual(SettingTexts.FindVarying(setting), page.GetHelp(label).Setting, setting);
        }

        Assert.HasCount(varying.Count, varying.Select(SettingTexts.GetVaryingLabel).Distinct());
    }

    /// <summary>One column more: only here it is known how many steps a game has before a learning.</summary>
    [TestMethod]
    public async Task ColumnsWithoutEnemiesHaveTheirTexts()
    {
        await using var context = CreateContext();

        AssertColumns(
            context.RenderPage<StartTrainingPage>(),
            hasBothSides: false,
            SettingTexts.StageWidth, SettingTexts.StageHeight, SettingTexts.StageEpisodes, SettingTexts.StageMaxTurns,
            SettingTexts.StageEnemies, SettingTexts.StageLongestEpisode, SettingTexts.StagePenaltyPerStep,
            SettingTexts.StageStepsPerGame, SettingTexts.StageGames);
    }

    [TestMethod]
    public async Task EverySettingOfRunHasItsText()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await SetEnemiesAsync(page);

        AssertSettings(
            page,
            [.. Episode, SettingTexts.Seed, SettingTexts.StepsPerSecond, SettingTexts.PauseBetweenTurns, SettingTexts.AsFastAsPossible]);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task EverySettingOfStartSeriesHasItsText(bool hasSameSeed)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartSeriesPage>();
        await SetEnemiesAsync(page);
        await SwitchAsync("Record episodes", isOn: true);
        await SwitchAsync("Same seed for all", hasSameSeed);

        page.WaitForAssertion(() => AssertSettings(
            page,
            [
                .. Episode, SettingTexts.Episodes, SettingTexts.Threads, SettingTexts.SameSeed,
                hasSameSeed ? SettingTexts.Seed with { Label = "Seed of all series" } : SettingTexts.Seed,
                SettingTexts.RecordEpisodes, SettingTexts.RecordingOutcome, SettingTexts.RecordingStepsFrom, SettingTexts.RecordingStepsTo,
                SettingTexts.RecordingPathFrom, SettingTexts.RecordingPathTo, SettingTexts.RecordingMaximum,
                SettingTexts.RecordMoveProbabilities,
            ]));

        Task SwitchAsync(string label, bool isOn) => page.FindAll("label").Single(item => item.TextContent.Trim() == label)
            .QuerySelector("input")!.ChangeAsync(isOn);
    }

    /// <summary>
    /// AC-53, for every number field of a mode. The table of the stages keeps its layout (requirement 42), so there only the errors.
    /// </summary>
    [TestMethod]
    [DataRow("Hero")]
    [DataRow("Enemies")]
    [DataRow("BothInTurns")]
    public async Task RangeOfNewTrainingIsShownOnlyWithTheFocusAndAnErrorAlways(string mode)
    {
        await using var context = CreateContext();
        var page = await RenderNewTrainingAsync(context, mode);
        var labels = page.FindAll(".mud-main-content input[aria-label]:not([type=checkbox]):not([readonly])")
            .Select(input => input.GetAttribute("aria-label")!).Where(label => label != "Name").ToArray();
        Assert.IsGreaterThan(15, labels.Length);

        foreach (var label in labels.Where(label => !NumberOfStage().IsMatch(label)))
        {
            Assert.IsTrue(page.IsHintOnlyWithFocus(label), label);
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.GetDescription(label).TextContent), label);
        }

        foreach (var label in labels)
        {
            var before = page.GetValue(label);

            await page.SetAsync(label, "many");

            // MudBlazor shows the text without the focus only when the whole field is marked as wrong.
            page.WaitForAssertion(() => Assert.AreEqual("true", page.GetInput(label).GetAttribute("aria-invalid"), label));
            Assert.IsNotNull(
                page.GetInput(label).Closest(".mud-input-control.mud-input-error")
                    ?.QuerySelectorAll(".mud-input-helper-text").FirstOrDefault(text => !string.IsNullOrWhiteSpace(text.TextContent)),
                label);
            Assert.AreEqual(label, page.GetInput(label).GetAttribute("aria-label"));
            await page.SetAsync(label, before ?? "");
        }
    }

    /// <summary>AC-53: also in New training the reason is there without the focus, for both radii.</summary>
    [TestMethod]
    [DataRow("Hero", "Enemy brain", "Enemy vision radius")]
    [DataRow("Enemies", "Brain of the hero", "Vision radius")]
    public async Task ReasonOfALockedFieldOfNewTrainingIsAlwaysShown(string mode, string brain, string radius)
    {
        await using var context = CreateContext();
        var page = await RenderNewTrainingAsync(context, mode);
        Assert.IsTrue(page.IsHintOnlyWithFocus(radius));

        UiTestContext.ChooseBrain(page, page, mode == "Hero" ? TestData.EnemyModel.Name : TestData.Model.Name, brain);

        page.WaitForAssertion(() => Assert.IsTrue(page.GetInput(radius).IsDisabled()));
        Assert.AreEqual("The one of the model", page.GetDescription(radius).TextContent.Trim());
        Assert.IsFalse(page.IsHintOnlyWithFocus(radius));
        Assert.AreEqual("The one of the model", page.GetHelp(radius).Note);
        Assert.AreEqual(SettingTexts.VisionRadius.Explanation == page.GetHelp(radius).Setting.Explanation, mode == "Enemies");
    }

    private static SettingText GetThreshold(string success) => SettingTexts.GetThreshold($"Threshold, % of {success}", 1_000);

    private static void AssertSettings(IRenderedComponent<MainLayout> page, params SettingText[] expected)
    {
        var shown = page.FindAll(".mud-main-content input:not([type=hidden])").Select(input =>
        {
            // A switch has its label around it.
            var name = input.GetAttribute("aria-label") ?? input.Closest("label")?.TextContent.Trim();
            Assert.IsFalse(string.IsNullOrEmpty(name), input.OuterHtml);
            return (Label: NumberOfStage().Replace(name!, "#"), Explanation: page.GetExplanation(input));
        });
        Assert.AreSequenceEqual(
            expected.Select(setting => $"{setting.Label}: {setting.Explanation}").Order(StringComparer.Ordinal),
            shown.Select(setting => $"{setting.Label}: {setting.Explanation}").Distinct().Order(StringComparer.Ordinal));

        // The tooltip has the same: it begins with the full label.
        var tooltips = page.FindComponents<SettingHelp>()
            .Select(help => (NumberOfStage().Replace(help.Instance.Setting.Label, "#"), help.Instance.Setting.Explanation)).ToHashSet();
        foreach (var setting in expected)
        {
            Assert.Contains((setting.Label, setting.Explanation), tooltips);
        }
    }

    /// <summary>All but the first and the last one, which are for the number of the stage and for the buttons.</summary>
    private static void AssertColumns(IRenderedComponent<MainLayout> page, bool hasBothSides, params SettingText[] expected)
    {
        var heads = page.FindAll(".new-stages thead th").ToArray()[1..^1]
            .Select(head =>
            {
                var explanation = head.QuerySelector("[hidden]");
                Assert.IsNotNull(explanation, head.TextContent);
                return $"{head.QuerySelector("[aria-describedby]")?.TextContent.Trim()}: {explanation.TextContent}";
            });
        Assert.AreSequenceEqual(
            expected.Select(setting =>
                $"{setting.Label}{(hasBothSides && (setting == SettingTexts.StageLongestEpisode || setting == SettingTexts.StagePenaltyPerStep) ? ", hero / enemy" : "")}: {setting.Explanation}"),
            heads);
    }

    private static async Task<IRenderedComponent<MainLayout>> RenderNewTrainingAsync(UiTestContext context, string mode)
    {
        var page = context.RenderPage<StartTrainingPage>();
        await SetEnemiesAsync(page);
        var field = page.FindComponents<MudSelect<string>>()
            .Single(select => select.FindAll("input[aria-label='Who learns']").Count == 1);
        await page.InvokeAsync(() => field.Instance.SelectOption(mode));
        return page;
    }

    private static async Task SetEnemiesAsync(IRenderedComponent<MainLayout> page)
    {
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        await page.SetAsync("Enemies: the value", "2");
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetInputs("Enemy speed")));
    }

    private static UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, TestData.EnemyModel]);
        context.Api.ProposedStages = (_, _) => Task.FromResult(TestData.ProposedStages);
        return context;
    }

    [GeneratedRegex(@"(?<=[Ss]tage )\d+")]
    private static partial Regex NumberOfStage();
}
