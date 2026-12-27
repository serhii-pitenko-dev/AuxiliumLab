using AiSandBox.Api.Dtos;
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
                "Blocked steps: 12.3%",
                "Walked into an enemy: —",
                "Enemies in each other's way: —",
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

        figures = figures with { SuccessRate = null, WonSteps = null, WonTurns = null, BlockedSteps = new CountedShareDto(0, 0) };

        Assert.AreEqual(new FigureText("—", "no won or lost episodes yet"), FigureTexts.GetSuccessRate(figures));
        Assert.AreEqual(new FigureText("—", "no won or lost episodes yet"), FigureTexts.GetBlockedSteps(figures));
        Assert.AreEqual(new FigureText("—", "no won episodes yet"), FigureTexts.GetPath(figures));
        Assert.AreEqual(new FigureText("—", "no won episodes yet"), FigureTexts.GetAverage(figures.WonSteps));
        Assert.AreEqual(new FigureText("—", "no won episodes yet"), FigureTexts.GetMax(figures.WonTurns));
    }

    /// <summary>Spec 0021, requirements 12 and 17: a missing number is never 0, and the reason says which one is missing.</summary>
    [TestMethod]
    public void CollisionsHaveTheirNumbersOrTheReason()
    {
        const string old = "not recorded, because it was played before this was counted";
        var series = TestData.CreateSeries(16, SeriesStates.Completed) with { Won = 4, Lost = 4 };
        var without = TestData.CreateFigures(series) with { WalkedIntoEnemy = null, EnemiesInEachOthersWay = null };
        Assert.AreEqual(new FigureText("—", "no enemies"), FigureTexts.GetWalkedIntoEnemy(without));
        Assert.AreEqual(new FigureText("—", "no enemies"), FigureTexts.GetEnemiesInEachOthersWay(without));

        var notCounted = without with
        {
            Series = series with { Enemies = series.Enemies with { Count = 2 } }, EpisodesWithCollisions = 0,
        };
        Assert.AreEqual(new FigureText("—", old), FigureTexts.GetWalkedIntoEnemy(notCounted));
        Assert.AreEqual(new FigureText("—", old), FigureTexts.GetEnemiesInEachOthersWay(notCounted));
        Assert.IsNull(FigureTexts.GetCollisionRemark(notCounted));

        var resumed = notCounted with
        {
            EpisodesWithCollisions = 4,
            WalkedIntoEnemy = new CountedShareDto(1, 2),
            EnemiesInEachOthersWay = new CountedShareDto(0, 1_000),
        };
        Assert.AreEqual(
            new FigureText("50.0%", Detail: "1 of 2 caught episodes, from 4 of 8 episodes"),
            FigureTexts.GetWalkedIntoEnemy(resumed));
        Assert.AreEqual(
            new FigureText("0.0%", Detail: "0 of 1,000 steps of enemies, from 4 of 8 episodes"),
            FigureTexts.GetEnemiesInEachOthersWay(resumed));
        Assert.Contains("4 of 8 episodes", FigureTexts.GetCollisionRemark(resumed)!);
        Assert.AreEqual(
            new FigureText("—", "no caught episode, from 4 of 8 episodes"),
            FigureTexts.GetWalkedIntoEnemy(resumed with { WalkedIntoEnemy = new CountedShareDto(0, 0) }));
    }
}
