using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>Spec 0019, requirements 18 to 21 and 10 on the page: bars, marks, sentences and names.</summary>
[TestClass]
public sealed class ChartsRunsTests : ChartsPageTestBase
{
    /// <summary>
    /// 7 bars of 50 in 704 pixels leave 118 for each of the 3 groups. A share of a third is 90.67 high, over the base at 292.
    /// </summary>
    [TestMethod]
    public async Task GroupsColoursAndMarksAreThoseCalculatedByHand()
    {
        await using var context = CreateContext();
        var trained = ChartData.Series(6) with { Brain = "TrainedModel", ModelId = 7, ModelName = "Same" };
        Series.AddRange(
        [
            ChartData.Series(1, 10, 50),
            ChartData.Series(2, 10, 50) with { Brain = "GoRight" },
            ChartData.Series(3, 10, 50),
            ChartData.Series(4, 50, 10),
            ChartData.Series(5, 20, 20),
            trained,
            trained with { Id = 7, ModelId = 8, ModelDeleted = true },
        ]);
        Figures = item => item.Id != 7 ? ChartData.Figures(item) : ChartData.Figures(item) with
        {
            Series = item with { Won = 0, Lost = 9, Failed = 1 },
            Losses = [new LossCountDto("TurnLimitReached", 2), new LossCountDto("Caught", 7)],
            WonSteps = null,
            PathRatio = null,
        };

        var page = Open(context, "?" + string.Join('&', Series.Select(item => $"series={item.Id}")));

        page.WaitForAssertion(() => Assert.AreSequenceEqual(["20x20", "10x50", "50x10"], GetTexts(page, ".chart-group-name")));
        Assert.AreSequenceEqual(["210", "478", "696"], GetAttributes(page, ".chart-group-name", "x"));
        Assert.AreSequenceEqual(["136", "186", "236", "404", "454", "504", "672"], GetAttributes(page, ".chart-bar", "x"));
        Assert.AreSequenceEqual(
            ["#257de0", "#00b894", "#f2a600", "#257de0", "#257de0", "#f47230", "#257de0"],
            GetAttributes(page, ".chart-bar", "fill"));
        Assert.AreSequenceEqual(
            ["90.67", "90.67", "0", "90.67", "90.67", "90.67", "90.67"], GetAttributes(page, ".chart-bar", "height"));
        Assert.AreSequenceEqual(
            ["33.3%", "33.3%", "0", "33.3%", "33.3%", "33.3%", "33.3%"], GetTexts(page, ".chart-bar-value"));
        Assert.AreSequenceEqual(
            ["Random", "Go right", "Same, id 7", "Same (deleted), id 8"], GetTexts(page, ".chart-legend-item"));

        await ChooseAsync(page, 0, RunValue.Caught);
        Assert.AreSequenceEqual(["44.4%", "44.4%", "77.8%"], GetTexts(page, ".chart-bar-value")[..3]);
        await ChooseAsync(page, 0, RunValue.TurnLimit);
        Assert.AreSequenceEqual(["22.2%", "22.2%", "22.2%"], GetTexts(page, ".chart-bar-value")[..3]);

        // The series without a won episode keeps its place, but has no bar.
        foreach (var (value, text) in new[] { (RunValue.AverageSteps, "1,005.3"), (RunValue.Path, "1.24") })
        {
            await ChooseAsync(page, 0, value);
            Assert.AreSequenceEqual(["136", "186", "404", "454", "504", "672"], GetAttributes(page, ".chart-bar", "x"));
            Assert.AreEqual((text, "—"), (GetTexts(page, ".chart-bar-value")[0], GetTexts(page, ".chart-bar-value")[2]));
            Assert.AreEqual("260", GetAttributes(page, ".chart-bar-value", "x")[2]);
            await MoveAsync(page, 260, 100);
            Assert.AreSequenceEqual([value.Name, "— (no won episodes yet)"], page.GetRows(".chart-tooltip")[^1]);
        }
    }

    /// <summary>What Host says about equal ready maps, and the axis, decide which sentences there are.</summary>
    [TestMethod]
    public async Task PageNamesTheDifferencesOfTheDrawnSeries()
    {
        await using var context = CreateContext();
        var ready = ChartData.Series(6) with { BlockSharePercent = null, MapSource = new MapSourceDto(MapSourceDto.Json) };
        Series.AddRange(
        [
            ready with { Id = 5, MapSource = new(MapSourceDto.Recording, 1, 2, 3) }, ready with { Seed = 2 },
            ready with { Id = 7, Width = 30, MaxTurns = 9 },
        ]);
        ReadyMapGroups = [[5, 6], [7]];
        var page = Open(context, "?series=5&series=6&series=7");

        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".chart-bar")));
        Assert.IsEmpty(GetSentences());

        await ChooseAxisAsync(page, RunAxis.VisionRadius);
        Assert.AreSequenceEqual(
            ["The map sizes are different.", "The maximum turns are different.", "The ready maps are different."], GetSentences());

        // Without the third one the two equal maps are left.
        page.Find("[aria-label^='Remove Series 7']").Click();
        Assert.IsEmpty(GetSentences());

        await ChooseAxisAsync(page, RunAxis.BlockShare);
        Assert.AreSequenceEqual(
            ["Not drawn, because a ready map has no share of blocks: series 5, 6."], GetTexts(page, ".chart-not-drawn"));
        Assert.Contains("No added series has a value for Share of blocks.", page.Markup);
        Assert.IsEmpty(page.FindAll(".chart-remark"));

        string[] GetSentences() => GetTexts(page, ".chart-warnings .mud-alert-message > div");
    }

    /// <summary>All have markup in it, and two differ only at the end.</summary>
    [TestMethod]
    public async Task NamesOfModelsAreTextAndCanBeToldApart()
    {
        await using var context = CreateContext();
        var name = Html + new string('a', 60);
        var trained = ChartData.Series(5) with { Brain = "TrainedModel", ModelId = 7, ModelName = name + "1" };
        Series.AddRange(
        [
            trained,
            trained with { Id = 6, ModelId = 8, ModelName = name + "2", ModelDeleted = true },
            trained with
            {
                Id = 7,
                Enemies = TestData.NoEnemies with { Count = 2, Brain = "TrainedModel", ModelId = 9, ModelName = Html },
            },
            ChartData.Series(8),
        ]);
        var page = Open(context, "?series=5&series=6&series=7");
        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".chart-bar")));

        // 19 characters of the beginning and 16 of the end.
        var end = new string('a', 15);
        string[] shortNames =
        [
            $"<b id=\"evil\">bold</…{end}1, id 7", $"<b id=\"evil\">bold</…{end}2 (deleted), id 8",
            $"<b id=\"evil\">bold</…{end}1, id 7 against {Html}, id 9",
        ];
        string[] fullNames = [$"{name}1, id 7", $"{name}2 (deleted), id 8", $"{name}1, id 7 against {Html}, id 9"];
        Assert.AreSequenceEqual(shortNames, GetTexts(page, ".chart-legend-item"));
        Assert.AreSequenceEqual(fullNames, GetAttributes(page, ".chart-legend-item", "title"));
        Assert.AreSequenceEqual(
            shortNames.Select((text, index) => $"Series {index + 5}: {text}"), GetTexts(page, ".chart-item"));
        Assert.AreSequenceEqual(
            fullNames.Select((text, index) => $"Series {index + 5}: {text}"), GetAttributes(page, ".chart-item", "title"));

        // The bars are 50 wide around the middle of the only group at 428.
        foreach (var (index, text) in fullNames.Index())
        {
            await MoveAsync(page, 378 + (50 * index), 100);
            Assert.AreSequenceEqual(["Brains", text], page.GetRows(".chart-tooltip")[0]);
        }

        page.Click("Add series");
        page.WaitForAssertion(() => Assert.HasCount(4, page.GetRows(".mud-dialog")));
        Assert.AreEqual($"{name}2 (deleted)", page.GetRows(".mud-dialog")[1][2]);
        Assert.IsEmpty(page.FindAll("#evil"));
    }

    [TestMethod]
    public async Task NamesOfTrainingsAreTextAndCanBeToldApart()
    {
        await using var context = CreateContext();
        var name = Html + new string('a', 60);
        AddTraining(3, TrainingStates.Completed, ChartData.Point(1, 5));
        AddTraining(4, TrainingStates.Completed, ChartData.Point(1, 5));
        Trainings[3] = Trainings[3] with { Name = name + "1" };
        Trainings[4] = Trainings[4] with { Name = name + "2" };
        var page = Open(context, "?training=3");
        page.Click("Add trainings");
        page.WaitForAssertion(() => Assert.HasCount(2, page.GetRows(".mud-dialog")));
        Assert.AreSequenceEqual([name + "2", name + "1"], page.GetRows(".mud-dialog").Select(row => row[2]));
        await page.GetInput("Training 4, hero").ChangeAsync(true);
        page.ClickDialog("Add");
        page.WaitForAssertion(() => Assert.HasCount(2, GetPaths(page)));

        var end = new string('a', 15);
        string[] shortNames = [$"<b id=\"evil\">bold</…{end}1, id 3, hero", $"<b id=\"evil\">bold</…{end}2, id 4, hero"];
        string[] fullNames = [$"{name}1, id 3, hero", $"{name}2, id 4, hero"];
        Assert.AreSequenceEqual(shortNames, GetTexts(page, ".chart-legend-item"));
        Assert.AreSequenceEqual(shortNames, GetTexts(page, ".chart-item"));
        Assert.AreSequenceEqual(fullNames, GetAttributes(page, ".chart-item", "title"));

        // Both lines have their only point in the same place.
        await MoveAsync(page, 700, 100);
        Assert.AreSequenceEqual(fullNames, page.GetRows(".chart-tooltip").Select(row => row[1]));
        Assert.IsEmpty(page.FindAll("#evil"));
    }

    private static string?[] GetAttributes(IRenderedComponent<MainLayout> page, string selector, string name) =>
        [.. page.FindAll(selector).Select(item => item.GetAttribute(name))];
}
