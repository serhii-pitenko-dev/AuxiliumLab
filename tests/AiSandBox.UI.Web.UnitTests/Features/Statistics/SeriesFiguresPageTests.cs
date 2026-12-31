using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics;

/// <summary>Requirement 17 of spec 0005.</summary>
[TestClass]
public sealed class SeriesFiguresPageTests
{
    private List<SeriesDto> list = [];

    [TestMethod]
    public async Task RowHasRoundedFiguresAndAReasonForAMissingOne()
    {
        await using var context = CreateContext(2, 1);
        context.Api.FiguresList = (_, _, _) => Task.FromResult(new PagedListDto<SeriesFiguresDto>(
            [
                TestData.CreateFigures(Get(2)),
                TestData.CreateFigures(Get(1)) with { WonSteps = null, PathRatio = null },
            ],
            2));

        var page = context.RenderPage<SeriesFiguresPage>();

        CollectionAssert.AreEqual(
            new List<string> { "2", "Random", "1,000", "80.3%", "1,002.3", "1.24", "12.3%" }, GetCells(page, 2));
        CollectionAssert.AreEqual(
            new List<string> { "1", "Random", "1,000", "80.3%", "—", "—", "12.3%" }, GetCells(page, 1));
        CollectionAssert.AreEqual(
            new List<string?> { "no won episodes yet", "no won episodes yet" },
            page.FindComponents<MudTooltip>().Select(tooltip => tooltip.Instance.Text)
                .Where(text => text!.StartsWith("no ", StringComparison.Ordinal)).ToList());
        Assert.HasCount(
            2, page.FindComponents<MudTooltip>().Where(tooltip => tooltip.Instance.Text == "12,345 of 100,000 steps of the hero"));
    }

    [TestMethod]
    public async Task ClickOnARowOpensAndClosesTheOtherFigures()
    {
        await using var context = CreateContext(16);
        var page = context.RenderPage<SeriesFiguresPage>();
        Assert.IsEmpty(page.FindComponents<FiguresPanel>());

        await GetRow(page, 16).ClickAsync();

        var panel = page.FindComponent<FiguresPanel>().Markup;
        foreach (var text in new[] { "900.5", "4,321", "1,441", "12.3%", "30 x 20", "Lost: turn limit reached" })
        {
            Assert.Contains(text, panel);
        }

        await GetRow(page, 16).ClickAsync();
        Assert.IsEmpty(page.FindComponents<FiguresPanel>());
    }

    /// <summary>Spec 0021, requirement 43.</summary>
    [TestMethod]
    [DataRow(0.012345, 12, "0.0123 s with 12 threads")]
    [DataRow(75.0, 1, "1 min 15 s with 1 thread")]
    [DataRow(0.012345, null, "0.0123 s")]
    [DataRow(null, 12, "—")]
    public async Task AverageTimePerEpisodeHasItsThreads(double? seconds, int? threads, string expected)
    {
        await using var context = CreateContext(16);
        list[0] = list[0] with { SecondsPerEpisode = seconds, UsedThreads = threads };
        var page = context.RenderPage<SeriesFiguresPage>();

        await GetRow(page, 16).ClickAsync();

        var panel = page.FindComponent<FiguresPanel>();
        var label = panel.FindAll("[tabindex='0']").Single(item => item.TextContent == "Average time per episode");
        Assert.Contains("up to about n times", panel.GetExplanation(label));
        Assert.AreEqual(expected, label.Closest(".mud-grid-item")!.LastElementChild!.TextContent);
    }

    /// <summary>Spec 0013, requirement 11.</summary>
    [TestMethod]
    public async Task DeletedModelIsNamedInTheListAndInTheComparison()
    {
        const string name = "PPO 30x30 b20 r5 #3 (deleted)";
        await using var context = CreateContext(2, 1);
        list[0] = list[0] with
        {
            Brain = "TrainedModel", ModelId = 3, ModelName = "PPO 30x30 b20 r5 #3", ModelDeleted = true,
        };
        var page = context.RenderPage<SeriesFiguresPage>();
        Assert.AreEqual(name, GetCells(page, 2)[1]);

        await TickAsync(page, 1);
        await TickAsync(page, 2);
        GetCompare(page).Click();

        page.WaitForAssertion(() => Assert.Contains(name, page.Find(".mud-dialog").TextContent));
    }

    [TestMethod]
    [DataRow(5, "5 cells")]
    [DataRow(0, "own cell only")]
    [DataRow(-1, "whole map")]
    public async Task PanelHasTheVisionRadiusInWords(int radius, string text)
    {
        await using var context = CreateContext(16);
        list[0] = list[0] with { VisionRadius = radius };
        var page = context.RenderPage<SeriesFiguresPage>();

        await GetRow(page, 16).ClickAsync();

        Assert.Contains(text, page.FindComponent<FiguresPanel>().Markup);
    }

    [TestMethod]
    public async Task PageIsReadOnceAndWithRefresh()
    {
        await using var context = CreateContext(3, 2, 1);
        var page = context.RenderPage<SeriesFiguresPage>();
        await AdvanceAsync(context, page, 60);
        CollectionAssert.AreEqual(new List<string> { "figures list 0 30" }, context.Api.Calls.ToList());

        list.RemoveAt(1);
        GetButton(page, "Refresh").Click();

        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll("tbody tr")));
        await AdvanceAsync(context, page, 60);
        Assert.HasCount(2, context.Api.Calls);
        Assert.IsFalse(GetButton(page, "Refresh").IsDisabled());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FailedReadIsRepeatedUntilItSucceeds(bool isUnavailable)
    {
        await using var context = CreateContext(2, 1);
        var available = context.Api.FiguresList;
        context.Api.FiguresList = (_, _, _) =>
            throw (isUnavailable ? TestData.NotReady() : new ApiException("Broken", 500));
        var page = context.RenderPage<SeriesFiguresPage>();
        await AdvanceAsync(context, page, 30);
        Assert.IsGreaterThan(4, context.Api.Calls.Count);
        Assert.HasCount(1, context.History.Entries);
        Assert.IsTrue(GetButton(page, "Refresh").IsDisabled());

        context.Api.FiguresList = available;
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll("tbody tr")));
        var calls = context.Api.Calls.Count;
        await AdvanceAsync(context, page, 60);
        Assert.HasCount(calls, context.Api.Calls);
    }

    [TestMethod]
    public async Task ComparedSeriesIsTickedAlsoWhenItIsOnAnotherPage()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 40).Reverse().Select(id => (long)id)]);
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/statistics?compare=9");

        var page = context.RenderPage<SeriesFiguresPage>();

        page.WaitForAssertion(() =>
            Assert.Contains("Series 9 selected, tick the ones to compare with", page.Markup));
        Assert.IsTrue(GetButton(page, "Compare selected").IsDisabled());
        await TickAsync(page, 40);
        Assert.Contains("Series 40, 9 selected", page.Markup);
        Assert.IsFalse(GetButton(page, "Compare selected").IsDisabled());
        await GoToAsync(page, 2, id: 9);
        Assert.IsTrue(GetTick(page, 9).IsChecked());

        // The user can take it out again, and nothing puts it back.
        await GetTick(page, 9).ChangeAsync(false);
        await AdvanceAsync(context, page, 30);
        Assert.Contains("Series 40 selected, tick the ones to compare with", page.Markup);
        Assert.HasCount(1, context.Api.Calls.Where(call => call == "series 9"));
    }

    [TestMethod]
    [DataRow(5, "Series 5 does not exist, or no longer, so it is not selected.")]
    [DataRow(2, "Series 2 is not completed, so it cannot be selected here.")]
    public async Task ComparedSeriesWithoutFiguresIsSaidAndNothingIsTicked(int id, string text)
    {
        await using var context = CreateContext(3, 2, 1);
        list[1] = list[1] with { State = SeriesStates.Running };
        var navigation = context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo($"/statistics?compare={id}");

        var page = context.RenderPage<SeriesFiguresPage>();

        page.WaitForAssertion(() => Assert.Contains(text, page.Markup));
        Assert.DoesNotContain(" selected, ", page.Markup);
        Assert.IsFalse(page.FindAll("tbody input").Any(box => box.IsChecked()));
        await AdvanceAsync(context, page, 30);
        Assert.HasCount(1, context.Api.Calls.Where(call => call == $"series {id}"));
        Assert.IsEmpty(context.History.Entries);

        // The menu opens the same page without a series.
        await page.InvokeAsync(() => navigation.NavigateTo("/statistics"));
        page.WaitForAssertion(() => Assert.DoesNotContain(text, page.Markup));
    }

    [TestMethod]
    public async Task ComparedSeriesIsTickedWhenTheServerIsBack()
    {
        await using var context = CreateContext(2, 1);
        var available = context.Api.Series;
        context.Api.Series = (_, _) => throw TestData.NotReady();
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/statistics?compare=1");
        var page = context.RenderPage<SeriesFiguresPage>();
        await AdvanceAsync(context, page, 20);
        Assert.DoesNotContain("Series 1 selected", page.Markup);

        context.Api.Series = available;
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() => Assert.Contains("Series 1 selected", page.Markup));
    }

    [TestMethod]
    public async Task TicksAreKeptOverThePagesAndLimitTheComparison()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 40).Reverse().Select(id => (long)id)]);
        var page = context.RenderPage<SeriesFiguresPage>();
        Assert.IsTrue(GetCompare(page).IsDisabled());

        await TickAsync(page, 40);
        Assert.IsTrue(GetCompare(page).IsDisabled());
        await GoToAsync(page, 2, id: 1);
        await TickAsync(page, 1);
        Assert.IsFalse(GetCompare(page).IsDisabled());

        await GoToAsync(page, 1, id: 40);
        Assert.IsTrue(GetTick(page, 40).IsChecked());
        for (var id = 39; id >= 32; id--)
        {
            await TickAsync(page, id);
        }

        Assert.IsFalse(GetCompare(page).IsDisabled());
        await TickAsync(page, 31);
        Assert.IsTrue(GetCompare(page).IsDisabled());
        Assert.Contains("Series 40, 39, 38, 37, 36, 35, 34, 33, 32, 31, 1 selected, at most 10 can be compared", page.Markup);
        Assert.IsEmpty(page.FindComponents<FiguresPanel>());
    }

    [TestMethod]
    [DataRow(true, "Same conditions")]
    [DataRow(false, "Conditions differ")]
    public async Task ComparisonIsReadOnceAndWithRefresh(bool haveSameConditions, string mark)
    {
        await using var context = CreateContext(3, 2, 1);
        var page = context.RenderPage<SeriesFiguresPage>();
        await TickAsync(page, 1);
        await TickAsync(page, 3);
        context.Api.Figures = (ids, _) => Task.FromResult(Compare(ids) with { SameConditions = haveSameConditions });

        GetCompare(page).Click();

        var dialog = page.WaitForElement(".mud-dialog");
        page.WaitForAssertion(() => Assert.Contains(mark, dialog.TextContent));
        Assert.Contains("Series 3", dialog.TextContent);
        Assert.Contains("1,003.3", dialog.TextContent);
        Assert.DoesNotContain("Series 2", dialog.TextContent);
        await AdvanceAsync(context, page, 10);
        Assert.HasCount(1, context.Api.Calls.Where(call => call == "figures 1 3"));

        page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == "Refresh").Click();
        page.WaitForAssertion(() => Assert.HasCount(2, context.Api.Calls.Where(call => call == "figures 1 3")));
    }

    [TestMethod]
    public async Task TickedSeriesThatIsGoneIsTakenOutAndNamed()
    {
        await using var context = CreateContext(3, 2, 1);
        var page = context.RenderPage<SeriesFiguresPage>();
        foreach (var id in new[] { 1, 2, 3 })
        {
            await TickAsync(page, id);
        }

        list.RemoveAt(1);
        GetCompare(page).Click();

        page.WaitForAssertion(() => Assert.Contains("Same conditions", page.Find(".mud-dialog").TextContent));
        Assert.Contains("Series 2 no longer exists.", page.Find(".mud-dialog").TextContent);
        Assert.AreEqual(
            "Series 2 no longer exists. It is taken out of the comparison.", context.History.Entries.Single().Text);
        Assert.AreEqual("figures 1 3", context.Api.Calls[^1]);
        Assert.IsFalse(GetTick(page, 2).IsChecked());

        // Nothing is left to compare with.
        list.RemoveAt(1);
        page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == "Refresh").Click();

        page.WaitForAssertion(() =>
            Assert.Contains("Fewer than two of the selected series are left", page.Find(".mud-dialog").TextContent));
        Assert.IsTrue(GetCompare(page).IsDisabled());
    }

    [TestMethod]
    public async Task ComparedSeriesAreFromTheEarliestToTheLatest()
    {
        await using var context = CreateContext(12, 9, 6);
        var page = context.RenderPage<SeriesFiguresPage>();
        foreach (var id in new[] { 9, 6, 12 })
        {
            await TickAsync(page, id);
        }

        GetCompare(page).Click();

        page.WaitForAssertion(() => Assert.AreSequenceEqual(["Series 6", "Series 9", "Series 12"], GetColumns(page)));
        Assert.AreEqual("figures 6 9 12", context.Api.Calls[^1]);
        // The average steps of the won episodes are 1,000.25 and the id.
        Assert.AreSequenceEqual(["1,006.3", "1,009.3", "1,012.3"], GetAverageSteps(page));
        Assert.AreSequenceEqual(
            ["12", "9", "6"],
            page.FindAll(".mud-main-content tbody tr").Select(row => row.QuerySelectorAll("td")[1].TextContent.Trim()));

        list.RemoveAll(series => series.Id == 9);
        page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == "Refresh").Click();

        page.WaitForAssertion(() => Assert.AreSequenceEqual(["Series 6", "Series 12"], GetColumns(page)));
        Assert.AreSequenceEqual(["1,006.3", "1,012.3"], GetAverageSteps(page));
    }

    [TestMethod]
    public async Task PageThatIsGoneIsReplacedByTheLastOne()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 65).Reverse().Select(id => (long)id)]);
        var page = context.RenderPage<SeriesFiguresPage>();
        await GoToAsync(page, 3, id: 1);

        list = list[..35];
        GetButton(page, "Refresh").Click();

        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 31)));
        Assert.HasCount(5, page.FindAll("tbody tr"));
        CollectionAssert.AreEqual(
            new List<string> { "figures list 0 30", "figures list 60 30", "figures list 60 30", "figures list 30 30" },
            context.Api.Calls.ToList());
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    public async Task FiguresOfAPageThatWasLeftAreDropped()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 40).Reverse().Select(id => (long)id)]);
        var page = context.RenderPage<SeriesFiguresPage>();
        var late = new TaskCompletionSource<PagedListDto<SeriesFiguresDto>>();
        var now = context.Api.FiguresList!;
        context.Api.FiguresList = (skip, take, token) => skip == 30 ? late.Task : now(skip, take, token);
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(2));
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(1));

        await page.InvokeAsync(async () => late.SetResult(await now(30, 30, CancellationToken.None)));

        page.WaitForAssertion(() => Assert.HasCount(3, context.Api.Calls));
        page.WaitForAssertion(() => Assert.IsFalse(GetButton(page, "Refresh").IsDisabled()));
        Assert.IsNotNull(GetRow(page, 40));
        Assert.HasCount(30, page.FindAll("tbody tr"));
    }

    private UiTestContext CreateContext(params long[] ids)
    {
        list = [.. ids.Select(id => TestData.CreateSeries(id, SeriesStates.Completed))];
        var context = new UiTestContext();
        context.Api.FiguresList = (skip, take, _) =>
        {
            var completed = list.Where(series => series.State == SeriesStates.Completed).ToList();
            return Task.FromResult(new PagedListDto<SeriesFiguresDto>(
                [.. completed.Skip(skip).Take(take).Select(TestData.CreateFigures)], completed.Count));
        };
        context.Api.Series = (id, _) => Task.FromResult(Get(id));
        context.Api.Figures = (asked, _) => Task.FromResult(Compare(asked));
        return context;
    }

    private SeriesDto Get(long id) => list.Find(series => series.Id == id) ?? throw TestData.SeriesNotFound();

    private SeriesComparisonDto Compare(IReadOnlyList<long> ids) =>
        new(true, [.. ids.Select(id => TestData.CreateFigures(Get(id)))], []);

    private static async Task AdvanceAsync(UiTestContext context, IRenderedComponent<MainLayout> page, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        }
    }

    /// <param name="page">The page.</param>
    /// <param name="number">The page of the table.</param>
    /// <param name="id">A series on it.</param>
    private static async Task GoToAsync(IRenderedComponent<MainLayout> page, int number, long id)
    {
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(number));
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, id)));
    }

    private static IElement GetRow(IRenderedComponent<MainLayout> page, long id) =>
        page.FindAll("tbody tr").Single(row => row.QuerySelectorAll("td").ElementAtOrDefault(1)?.TextContent == $"{id}");

    /// <summary>Without the box.</summary>
    private static List<string> GetCells(IRenderedComponent<MainLayout> page, long id) =>
        [.. GetRow(page, id).QuerySelectorAll("td").Skip(1).Select(cell => cell.TextContent.Trim())];

    private static IElement GetTick(IRenderedComponent<MainLayout> page, long id) => GetRow(page, id).QuerySelector("input")!;

    private static Task TickAsync(IRenderedComponent<MainLayout> page, long id) => GetTick(page, id).ChangeAsync(true);

    private static string[] GetColumns(IRenderedComponent<MainLayout> page) =>
    [
        .. page.FindAll(".mud-dialog thead th").Select(cell => cell.TextContent.Trim().Split('\n')[0].Trim())
            .Where(text => text.StartsWith("Series ", StringComparison.Ordinal)),
    ];

    /// <summary>The row of the dialog with these numbers.</summary>
    private static string[] GetAverageSteps(IRenderedComponent<MainLayout> page) => page.FindAll(".mud-dialog tbody tr")
        .Select(row => row.QuerySelectorAll("td").Select(cell => cell.TextContent.Trim()).ToArray())
        .Single(cells => cells[0] == "1,006.3");

    private static IElement GetCompare(IRenderedComponent<MainLayout> page) => GetButton(page, "Compare selected");

    private static IElement GetButton(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll("button").Single(button => button.TextContent.Trim() == text);
}
