using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Features.Series.Executions;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.EpisodeForms;

/// <summary>
/// Spec 0021, AC-44: the open lists have the names with their explanation, the names of the code are sent, and everywhere else
/// stand the names alone. What the user has named stays as it is. The brains in the lists are in <see cref="ModelChoiceTests"/>,
/// those of the charts in the tests of the charts.
/// </summary>
[TestClass]
public sealed class NamesOfPagesTests
{
    private readonly List<StartTrainingDto> sent = [];

    [TestMethod]
    [DataRow("Hero", "Hero (only the hero learns)")]
    [DataRow("Enemies", "Enemies (only the enemies learn)")]
    [DataRow("BothInTurns", "Both in turns (one learns, the other waits)")]
    [DataRow("BothAtOnce", "Both at once (both learn in the same games)")]
    public async Task ChosenModeIsSentWithTheNameOfTheCode(string mode, string entry)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();
        await page.ChooseWayAsync(EnemyWay.FixedNumber);
        await page.SetAsync("Enemies: the value", "2");

        var entries = Choose<string>(page, "Who learns", entry);

        Assert.AreSequenceEqual(
            [
                "Hero (only the hero learns)", "Enemies (only the enemies learn)", "Both in turns (one learns, the other waits)",
                "Both at once (both learn in the same games)",
            ],
            entries);
        page.WaitForAssertion(() => Assert.Contains(page.GetValue("Who learns")!, new[] { entry, entry[..entry.IndexOf(" (", StringComparison.Ordinal)] }));
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        Assert.AreEqual(mode, sent.Single().Learns);
    }

    [TestMethod]
    [DataRow("FixedNumber", "Fixed number (the same on every map)")]
    [DataRow("PercentOfCells", "% of cells (a share of the whole map)")]
    [DataRow("Per10x10ByArea", "Per 10x10, by area (2 x the side: 4 x as many)")]
    [DataRow("Per10x10BySide", "Per 10x10, by side (2 x the side: 2 x as many)")]
    public async Task ChosenWayIsSentWithTheNameOfTheCode(string way, string entry)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<StartTrainingPage>();

        // Another one first, so that the default alone is not enough.
        await page.ChooseWayAsync(way == "FixedNumber" ? EnemyWay.PercentOfCells : EnemyWay.FixedNumber);

        var entries = Choose<EnemyWay>(page, "Enemies: the way", entry);

        Assert.AreSequenceEqual(
            [
                "Fixed number (the same on every map)", "% of cells (a share of the whole map)",
                "Per 10x10, by area (2 x the side: 4 x as many)", "Per 10x10, by side (2 x the side: 2 x as many)",
            ],
            entries);
        await page.SetAsync("Enemies: the value", "1");
        page.Click("Start");
        page.WaitForAssertion(() => Assert.HasCount(1, sent));
        var enemies = sent.Single().Enemies!;
        Assert.AreEqual(way, enemies.Way ?? "FixedNumber");
    }

    /// <summary>
    /// A training from before the feature has the same names of the code. A mode or brain that this version does not know is shown as
    /// it is, and a model has the name of its user, also when that looks like one of these.
    /// </summary>
    [TestMethod]
    [DataRow("BothAtOnce", "Both at once", null, null, null)]
    [DataRow("Enemies", "Enemies", "GoRight", null, "Go right")]
    [DataRow("Enemies", "Enemies", "Sleeper", null, "Sleeper")]
    [DataRow("Enemies", "Enemies", "TrainedModel", "BothInTurns (x)", "BothInTurns (x)")]
    [DataRow("Tournament", "Tournament", null, null, null)]
    public async Task PageOfATrainingHasTheNameAlone(string learns, string mode, string? brain, string? model, string? shown)
    {
        await using var context = CreateContext();
        context.Api.Training = (_, _) => Task.FromResult(TestData.CreateTraining(3, TrainingStates.Completed) with
        {
            Name = "Random", Learns = learns, Brain = brain, ModelId = model is null ? null : 7, ModelName = model,
            Enemies = TestData.NoEnemies with { Count = 2, Brain = null },
        });

        var page = context.RenderPage<TrainingPage>((nameof(TrainingPage.Id), 3L));

        var texts = GetTexts(page);
        Assert.Contains(mode, texts);
        if (shown is not null)
        {
            Assert.Contains(shown, texts);
        }

        Assert.IsTrue(texts.Any(text => text.Contains("Random", StringComparison.Ordinal)), "The name of the training.");
        AssertHasNoExplanation(page);
    }

    [TestMethod]
    [DataRow(true, "GoRight", null, "Go right")]
    [DataRow(true, "Sleeper", null, "Sleeper")]
    [DataRow(true, "TrainedModel", "GoRight", "GoRight")]
    [DataRow(false, "GoRight", null, "Go right")]
    [DataRow(false, "Sleeper", null, "Sleeper")]
    [DataRow(false, "TrainedModel", "GoRight", "GoRight")]
    public async Task SeriesHasTheNameAloneInTheListAndInTheFigures(bool isList, string brain, string? model, string shown)
    {
        await using var context = CreateContext();
        var series = TestData.CreateSeries(16, SeriesStates.Completed) with
        {
            Brain = brain, ModelId = model is null ? null : 7, ModelName = model,
            Enemies = TestData.NoEnemies with { Count = 2, Brain = "Chaser" },
        };
        context.Api.FiguresList = (_, _, _) =>
            Task.FromResult(new PagedListDto<SeriesFiguresDto>([TestData.CreateFigures(series)], 1));
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([series], 1));

        var page = isList ? context.RenderPage<ExecutionsPage>() : context.RenderPage<SeriesFiguresPage>();

        page.WaitForAssertion(() => Assert.IsTrue(GetTexts(page).Any(text => text.Contains(shown, StringComparison.Ordinal))));
        Assert.AreEqual(shown == "GoRight", page.Markup.Contains("GoRight", StringComparison.Ordinal));
        AssertHasNoExplanation(page);
    }

    /// <summary>The preset has the name of a brain, and its own brain is one.</summary>
    [TestMethod]
    public async Task PresetKeepsTheNameThatTheUserGaveIt()
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>(
            [TestData.DefaultPreset, TestData.DefaultPreset with { Id = 8, Name = "Random", Brain = "GoRight" }]);
        var page = context.RenderPage<RunPage>();

        page.OpenPresets(page);
        var line = page.FindAll(".preset-lines button").Single(button => button.TextContent.Trim() == "Random");
        line.Click();

        page.WaitForAssertion(() => Assert.AreEqual("Random", page.GetValue("Preset")));
        Assert.AreEqual("Go right", page.GetValue("Brain"));
    }

    private static string[] Choose<T>(IRenderedComponent<MainLayout> page, string label, string entry)
    {
        page.FindComponents<MudSelect<T>>().Single(select => select.FindAll($"input[aria-label='{label}']").Count == 1)
            .Find("div.mud-input-control").MouseDown();
        var items = page.WaitForElements(".mud-popover-open .mud-list-item");
        var texts = items.Select(item => item.TextContent.Trim()).ToArray();
        items.Single(item => item.TextContent.Trim() == entry).Click();
        return texts;
    }

    /// <summary>Of everything that has no other element inside.</summary>
    private static string[] GetTexts(IRenderedComponent<MainLayout> page) =>
        [.. page.FindAll(".mud-main-content *").Where(item => item.ChildElementCount == 0).Select(item => item.TextContent.Trim())];

    private static void AssertHasNoExplanation(IRenderedComponent<MainLayout> page)
    {
        foreach (var explanation in new[]
        {
            "every step by chance", "looks for the exit on the right", "goes to the hero when it sees it", "learns)", "learn)",
            "the other waits", "in the same games)",
        })
        {
            Assert.DoesNotContain(explanation, page.Markup);
        }
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Models = _ => Task.FromResult<IReadOnlyList<ModelDto>>([TestData.Model, TestData.EnemyModel]);
        context.Api.ProposedStages = (_, _) => Task.FromResult(TestData.ProposedStages);
        context.Api.StartTraining = (training, _, _) =>
        {
            sent.Add(training);
            return Task.FromResult(new TrainingStartedDto(3, "Mine", 5));
        };
        return context;
    }
}
