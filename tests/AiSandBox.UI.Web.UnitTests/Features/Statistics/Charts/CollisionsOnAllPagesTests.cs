using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Features.Training.Details;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>Spec 0021, AC-22: the same results give the same shares on every page, and what cannot be calculated is a dash.</summary>
[TestClass]
public sealed class CollisionsOnAllPagesTests : ChartsPageTestBase
{
    private static readonly string[] Names = [CollisionTexts.BlockedSteps, CollisionTexts.WalkedIntoEnemy, CollisionTexts.EnemiesInEachOthersWay];

    /// <summary>By series: the results, and the shares that were calculated by hand.</summary>
    private static readonly Dictionary<long, (int Enemies, CountedShareDto Blocked, CountedShareDto Walked, CountedShareDto InTheWay, string[] Shown)> Known = new()
    {
        [1] = (2, new(5, 40), new(1, 3), new(1, 6), ["12.5%", "33.3%", "16.7%"]),
        [2] = (0, new(0, 40), new(0, 0), new(0, 0), ["0.0%", "—", "—"]),

        // Enemies, but nobody was caught.
        [3] = (2, new(1, 40), new(0, 0), new(0, 8), ["2.5%", "—", "0.0%"]),
    };

    [TestMethod]
    public async Task SeriesHasTheSameSharesInTheTableThePanelAndTheComparison()
    {
        await using var context = CreateContextWithSeries();
        var page = context.RenderPage<SeriesFiguresPage>();

        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll("tbody tr")));
        foreach (var id in Known.Keys)
        {
            var row = GetRow(page, id);
            Assert.AreEqual(Known[id].Shown[0], row.QuerySelectorAll("td")[^1].TextContent.Trim());
            await row.ClickAsync();
            page.WaitForAssertion(() => Assert.HasCount(1, page.FindComponents<FiguresPanel>()));
            var panel = Normalize(string.Concat(page.FindComponent<FiguresPanel>().Nodes.Select(node => node.TextContent)));
            foreach (var (name, shown) in Names.Zip(Known[id].Shown))
            {
                Assert.Contains($"{name}: {shown}", panel);
            }

            await GetRow(page, id).ClickAsync();
        }

        foreach (var id in Known.Keys)
        {
            await GetRow(page, id).QuerySelector("input")!.ChangeAsync(true);
        }

        page.Click("Compare selected");
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".mud-dialog table")));
        page.WaitForAssertion(() =>
        {
            foreach (var (index, name) in Names.Index())
            {
                var row = page.FindAll(".mud-dialog tr").Single(item => item.Children[0].TextContent.Trim() == name);
                Assert.AreSequenceEqual(
                    Known.Values.Select(item => item.Shown[index]), row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim()));
            }
        });
    }

    [TestMethod]
    public async Task ChartOfRunsHasTheSameSharesAndNoBarForAMissingOne()
    {
        await using var context = CreateContextWithSeries();
        var page = Open(context, "?series=1&series=2&series=3");
        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll(".chart-bar")));

        foreach (var (index, value) in new[] { RunValue.BlockedSteps, RunValue.WalkedIntoEnemy, RunValue.EnemiesInEachOthersWay }.Index())
        {
            await ChooseAsync(page, 0, value);

            // The text at a bar of height 0 is shorter. The order is that of the chart.
            var expected = Known.Values.Select(item => item.Shown[index]).ToArray();
            Assert.AreSequenceEqual(
                expected.Order(StringComparer.Ordinal),
                GetTexts(page, ".chart-bar-value").Select(text => text == "0" ? "0.0%" : text).Order(StringComparer.Ordinal));
            Assert.HasCount(expected.Count(text => text != "—"), page.FindAll(".chart-bar"));
        }
    }

    /// <summary>The columns of the enemies are there when the training has some, with a dash in a stage without them.</summary>
    [TestMethod]
    public async Task PageOfATrainingHasTheSameShares()
    {
        await using var context = CreateContext();
        context.Api.Training = (_, _) => Task.FromResult(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            [
                .. Known.Select(item => TestData.CreateStage((int)item.Key, TrainingStageStates.Reached, 10_000, 0.9) with
                {
                    WithEnemies = item.Value.Enemies > 0, EnemyCount = item.Value.Enemies, BlockedSteps = item.Value.Blocked,
                    WalkedIntoEnemy = item.Value.Walked, EnemiesInEachOthersWay = item.Value.InTheWay,
                }),
            ]) with
        {
            Enemies = TestData.NoEnemies with { Count = 2 },
        });

        var page = context.RenderPage<TrainingPage>((nameof(TrainingPage.Id), 3L));

        var heads = page.FindAll("th").Select(head => Normalize(head.TextContent)).ToArray();
        foreach (var name in Names)
        {
            Assert.Contains(name, heads);
        }

        var rows = page.GetRows(".training-stages");
        Assert.HasCount(3, rows);
        foreach (var (row, known) in rows.Zip(Known.Values))
        {
            // After found, caught and turn limit.
            Assert.AreSequenceEqual(known.Shown, row[5..8]);
        }
    }

    /// <summary>AC-23: a stage from before the feature has its other shares, and a dash with the reason instead of these.</summary>
    [TestMethod]
    public async Task OldStageHasADashAndTheReason()
    {
        await using var context = CreateContext();
        context.Api.Training = (_, _) => Task.FromResult(TestData.CreateTraining(
            3,
            TrainingStates.Completed,
            TestData.CreateStage(1, TrainingStageStates.Reached, 10_000, 0.9) with
            {
                WithEnemies = true, EnemyCount = 2, BlockedSteps = null, WalkedIntoEnemy = null, EnemiesInEachOthersWay = null,
            }) with
        {
            Enemies = TestData.NoEnemies with { Count = 2 },
        });

        var page = context.RenderPage<TrainingPage>((nameof(TrainingPage.Id), 3L));

        var row = page.GetRows(".training-stages").Single();
        Assert.AreEqual("90.0%", row[2]);
        Assert.AreSequenceEqual(["—", "—", "—"], row[5..8]);
        // The fourth one is the count of games with fewer enemies.
        Assert.HasCount(4, page.FindAll($".training-stages [aria-label='{CollisionTexts.NotRecorded}']"));
    }

    private static string Normalize(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IElement GetRow(IRenderedComponent<MainLayout> page, long id) =>
        page.FindAll("tbody tr").Single(row => row.QuerySelectorAll("td").ElementAtOrDefault(1)?.TextContent == $"{id}");

    private UiTestContext CreateContextWithSeries()
    {
        foreach (var (id, known) in Known)
        {
            var series = ChartData.Series(id);
            Series.Add(series with { Enemies = series.Enemies with { Count = known.Enemies } });
        }

        Figures = item => ChartData.Figures(item) with
        {
            EpisodesWithCollisions = 9,
            BlockedSteps = Known[item.Id].Blocked,
            WalkedIntoEnemy = Known[item.Id].Walked,
            EnemiesInEachOthersWay = Known[item.Id].InTheWay,
        };
        return CreateContext();
    }
}
