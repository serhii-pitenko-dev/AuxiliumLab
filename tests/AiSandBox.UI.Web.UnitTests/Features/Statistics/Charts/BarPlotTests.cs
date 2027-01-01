using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

[TestClass]
public sealed class BarPlotTests
{
    /// <summary>The field is 400 wide.</summary>
    private const double Width = 496;

    [TestMethod]
    public void GroupsAreInTheOrderOfTheCellsThenOfTheWidth()
    {
        var plot = Create(
            RunAxis.MapSize, RunValue.Success, ChartData.Series(1, 50, 10), ChartData.Series(2, 20, 20), ChartData.Series(3, 10, 50),
            ChartData.Series(4) with { Brain = "GoRight" }, ChartData.Series(5));

        Assert.AreSequenceEqual(["20x20", "10x50", "50x10"], plot.Groups.Select(group => group.Text));
        // By pair, then by id: two series of a pair are two bars with one fill.
        Assert.AreSequenceEqual([2L, 5L, 4L], plot.Groups[0].Bars.Select(bar => bar.Figures.Series.Id));
        Assert.AreSequenceEqual([0, 0, 1], plot.Groups[0].Bars.Select(bar => bar.Fill));
    }

    /// <summary>5 bars and 3 groups in 400 pixels: every bar has 50, and so has the gap of a group.</summary>
    [TestMethod]
    public void BarsAreWhereTheyAreCalculatedByHand()
    {
        var plot = Create(
            RunAxis.MapSize, RunValue.Success, ChartData.Series(1, 10, 10), ChartData.Series(2, 10, 10), ChartData.Series(3, 10, 10),
            ChartData.Series(4, 20, 20), ChartData.Series(5, 30, 30));

        Assert.AreEqual(48, plot.BarWidth);
        double[] expected = [126, 176, 226, 326, 426];
        foreach (var (center, bar) in expected.Zip(plot.Bars))
        {
            Assert.AreEqual(center, bar.Center, 1e-9);
            // A third of 272 over the base at 292.
            Assert.AreEqual(292 - (272 / 3.0), bar.Top, 1e-9);
        }

        Assert.AreSame(plot.Bars.ElementAt(3), plot.Find(349));
        Assert.IsNull(plot.Find(276));
    }

    [TestMethod]
    [DataRow("Success", "33.3%")]
    [DataRow("Caught", "44.4%")]
    [DataRow("Turn limit", "22.2%")]
    [DataRow("Average steps of won episodes", "1,001.3")]
    [DataRow("Path compared with the shortest", "1.24")]
    [DataRow("Blocked steps", "12.3% (12,345 of 100,000 steps of the hero)")]
    [DataRow("Walked into an enemy", "— (no enemies)")]
    [DataRow("Enemies in each other's way", "— (no enemies)")]
    public void ValuesAreOfTheEpisodesWithAResult(string value, string text)
    {
        var plot = Create(RunAxis.MapSize, RunValue.All.Single(item => item.Name == value), ChartData.Series(1));

        var lines = BarTooltip.GetLines(plot, plot.Bars.Single());

        Assert.AreSequenceEqual(
            [("Brains", "Random"), ("Episodes with a result", "9"), ("Episodes without a result", "1"), (value, text)], lines);
    }

    [TestMethod]
    public void MissingValueIsADashAndZeroIsNot()
    {
        var runs = Read(ChartData.Series(1), ChartData.Series(2));
        runs.Items[0].Figures = runs.Items[0].Figures! with { WonSteps = null };
        runs.Items[1].Figures = runs.Items[1].Figures! with { Series = ChartData.Series(2) with { Won = 0 } };

        var steps = BarPlot.Create(runs.Items, RunAxis.MapSize, RunValue.AverageSteps, Width).Bars.First();
        Assert.AreEqual((null, "—"), (steps.Value, steps.Text));
        var success = BarPlot.Create(runs.Items, RunAxis.MapSize, RunValue.Success, Width).Bars.Last();
        Assert.AreEqual((0, "0", 292), (success.Value, success.Text, success.Top));
    }

    [TestMethod]
    public void WholeMapIsTheLastVisionRadiusAndAReadyMapHasNoShareOfBlocks()
    {
        SeriesDto[] series =
        [
            ChartData.Series(1) with { VisionRadius = -1 }, ChartData.Series(2) with { VisionRadius = 7 }, Ready(3) with { VisionRadius = 0 },
        ];

        Assert.AreSequenceEqual(
            ["own cell only", "7 cells", "whole map"],
            Create(RunAxis.VisionRadius, RunValue.Success, series).Groups.Select(group => group.Text));
        Assert.AreSequenceEqual(
            [1L, 2L], Create(RunAxis.BlockShare, RunValue.Success, series).Bars.Select(bar => bar.Figures.Series.Id));
    }

    /// <summary>Spec 0021, requirement 27.</summary>
    [TestMethod]
    public void SeriesAreGroupedByTheSettingOfTheirEnemies()
    {
        SeriesDto[] series =
        [
            Ready(1) with { Enemies = Enemies(null, null, 9) }, Set(2, "Per10x10BySide", 3, 6), Set(3, "Per10x10BySide", 3.00m, 9),
            Set(4, "PercentOfCells", 2.5m, 10), Set(5, "PercentOfCells", 10, 40), Set(6, "FixedNumber", null, 9),
            Set(7, "FixedNumber", null, 0), Set(8, "Per10x10ByArea", 0, 0),
        ];

        Assert.AreSequenceEqual(
            [
                "no enemies: 7 8", "9 enemies: 6", "2.5% of cells: 4", "10% of cells: 5", "3 per 10x10 by side: 2 3", "Ready map: 1",
            ],
            Create(RunAxis.EnemySetting, RunValue.Success, series).Groups.Select(
                group => $"{group.Text}: {string.Join(' ', group.Bars.Select(bar => bar.Figures.Series.Id).Order())}"));
        Assert.AreSequenceEqual(
            ["0", "6", "9", "10", "40"],
            Create(RunAxis.EnemyCount, RunValue.Success, series).Groups.Select(group => group.Text));

        static SeriesDto Set(long id, string way, decimal? value, int count) =>
            ChartData.Series(id) with { Enemies = Enemies(way, value, count) };

        static EnemiesDto Enemies(string? way, decimal? value, int count) =>
            TestData.NoEnemies with { Way = way, Value = value, Count = count };
    }

    [TestMethod]
    public void ModelsAreTheSameWhenTheirIdsAre()
    {
        var model = ChartData.Series(1) with { Brain = "TrainedModel", ModelId = 7, ModelName = "Same" };
        var runs = Read(
            model,
            model with { Id = 2, ModelId = 8, ModelDeleted = true },
            model with { Id = 3, ModelName = "Other" },
            model with { Id = 4, Enemies = TestData.NoEnemies with { Count = 2 } },
            model with { Id = 5, Enemies = TestData.NoEnemies with { Count = 3 } });

        Assert.AreSequenceEqual([0, 1, 0, 2, 2], runs.Items.Select(run => run.Fill));
        Assert.AreEqual("Same (deleted), id 8", BrainPair.GetShortName(runs.Items[1].Figures!.Series));
        Assert.AreEqual("Same, id 7 against Chaser", BrainPair.GetShortName(runs.Items[4].Figures!.Series));
    }

    [TestMethod]
    public void ThirtySeriesHaveRoom()
    {
        var plot = Create(
            RunAxis.MapSize, RunValue.AverageSteps,
            [.. Enumerable.Range(1, 30).Select(id => ChartData.Series(id, 100, id) with { Brain = $"Brain {id}" })]);

        Assert.AreSequenceEqual(Enumerable.Range(0, 30), plot.Bars.Select(bar => bar.Fill));
        Assert.IsLessThanOrEqualTo(476, plot.Bars.Last().Center + (plot.BarWidth / 2));
        // No room for the texts over the bars; those of the groups are in three lines.
        Assert.IsTrue(plot.Bars.All(bar => bar.Text is null));
        Assert.AreSequenceEqual([0, 1, 2, 0], plot.Groups.Take(4).Select(group => group.Line));
    }

    /// <summary>Also the one on the axis. A ready map has no share of blocks to name.</summary>
    [TestMethod]
    public void TooltipNamesOnlySettingsThatDifferBetweenTheDrawnSeries()
    {
        var enemies = TestData.NoEnemies with { Count = 2 };
        var plot = Create(
            RunAxis.MapSize, RunValue.Success,
            ChartData.Series(1) with { Enemies = enemies, VisionRadius = -1 },
            ChartData.Series(2, 30, 10) with { Enemies = enemies with { Speed = 9 }, BlockSharePercent = 30 },
            Ready(3) with { Enemies = enemies with { Distance = null } });

        var bars = plot.Bars.OrderBy(bar => bar.Figures.Series.Id).Select(bar => BarTooltip.GetLines(plot, bar)).ToList();

        (string, string)[] end = [("Episodes with a result", "9"), ("Episodes without a result", "1"), ("Success", "33.3%")];
        Assert.AreSequenceEqual(
            [
                ("Brains", "Random against Chaser"), ("Map size", "20x20"), ("Share of blocks", "20%"), ("Map source", "Generated"),
                ("Vision radius of the hero", "whole map"), ("Speed of the enemies", "2"), .. end,
            ],
            bars[0]);
        Assert.AreSequenceEqual(
            [
                ("Brains", "Random against Chaser"), ("Map size", "30x10"), ("Share of blocks", "30%"), ("Map source", "Generated"),
                ("Vision radius of the hero", "5 cells"), ("Speed of the enemies", "9"), .. end,
            ],
            bars[1]);
        Assert.AreSequenceEqual(
            [
                ("Brains", "Random against Chaser"), ("Map size", "20x20"), ("Map source", "Given as JSON"),
                ("Vision radius of the hero", "5 cells"), ("Speed of the enemies", "2"), .. end,
            ],
            bars[2]);
    }

    private static SeriesDto Ready(long id) =>
        ChartData.Series(id) with { BlockSharePercent = null, MapSource = new MapSourceDto(MapSourceDto.Json) };

    private static BarPlot Create(RunAxis axis, RunValue value, params SeriesDto[] series) =>
        BarPlot.Create(Read(series).Items, axis, value, Width);

    private static RunSet Read(params SeriesDto[] series)
    {
        var runs = new RunSet();
        runs.Add(series.Select(item => item.Id));
        runs.Take(runs.Items, new SeriesComparisonDto(true, [.. series.Select(ChartData.Figures)], []));
        return runs;
    }
}
