using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics;

[TestClass]
public sealed class FigureTextsTests
{
    [TestMethod]
    public void FiguresAreRounded()
    {
        var figures = TestData.CreateFigures(TestData.CreateSeries(16, SeriesStates.Completed));

        CollectionAssert.AreEqual(
            new List<string>
            {
                "Success rate: 80.3%",
                "Average steps: 1,016.3",
                "Average turns: 33.3",
                "Share of blocked steps: 12.3%",
                "Path compared with the shortest: 1.24",
                "Won: 200",
                "Lost: 49",
                "Failed: 1",
            },
            FigureTexts.Comparison.Select(line => $"{line.Label}: {line.Get(figures).Text}").ToList());
        Assert.AreEqual(new FigureText("900.5"), FigureTexts.GetMedian(figures.WonSteps));
        Assert.AreEqual(new FigureText("7"), FigureTexts.GetMin(figures.WonSteps));
        Assert.AreEqual(new FigureText("4,321"), FigureTexts.GetMax(figures.WonSteps));
    }

    [TestMethod]
    public void MissingFigureSaysWhy()
    {
        var figures = TestData.CreateFigures(TestData.CreateSeries(16, SeriesStates.Queued)) with { PathRatio = null };
        Assert.AreEqual(
            new FigureText("—", "no won episodes with a known shortest path yet"), FigureTexts.GetPath(figures));

        figures = figures with { SuccessRate = null, WonSteps = null, WonTurns = null, BlockedStepShare = null };

        Assert.AreEqual(new FigureText("—", "no won or lost episodes yet"), FigureTexts.GetSuccessRate(figures));
        Assert.AreEqual(new FigureText("—", "no won or lost episodes yet"), FigureTexts.GetBlockedStepShare(figures));
        Assert.AreEqual(new FigureText("—", "no won episodes yet"), FigureTexts.GetPath(figures));
        Assert.AreEqual(new FigureText("—", "no won episodes yet"), FigureTexts.GetAverage(figures.WonSteps));
        Assert.AreEqual(new FigureText("—", "no won episodes yet"), FigureTexts.GetMax(figures.WonTurns));
    }
}
