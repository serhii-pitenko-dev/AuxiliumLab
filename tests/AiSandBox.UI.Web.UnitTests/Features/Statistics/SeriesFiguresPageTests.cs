using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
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
        context.Api.Figures = (ids, _) => Task.FromResult(Compare(
            ids, figures => figures.Series.Id == 1 ? figures with { WonSteps = null, PathRatio = null } : figures));

        var page = context.RenderPage<SeriesFiguresPage>();

        CollectionAssert.AreEqual(
            new List<string> { "2", "Random", "Completed", "1,000", "80.3%", "1,002.3", "1.24" }, GetCells(page, 2));
        CollectionAssert.AreEqual(
            new List<string> { "1", "Random", "Completed", "1,000", "80.3%", "—", "—" }, GetCells(page, 1));
        CollectionAssert.AreEqual(
            new List<string?> { "no won episodes yet", "no won episodes yet" },
            page.FindComponents<MudTooltip>().Select(tooltip => tooltip.Instance.Text).ToList());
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

    [TestMethod]
    public async Task OnlyFiguresOfChangedSeriesAreReadAgain()
    {
        await using var context = CreateContext(3, 2, 1);
        var page = context.RenderPage<SeriesFiguresPage>();
        await PollAsync(context, page);
        CollectionAssert.AreEqual(
            new List<string> { "list 0 10", "figures 3 2 1", "list 0 10" }, context.Api.Calls.ToList());

        // The last change of a series: its figures cannot be read now.
        var figures = context.Api.Figures;
        list = [list[0], list[1] with { Won = 201 }, list[2]];
        context.Api.Figures = (_, _) => throw new ApiException("Broken", 500);
        await PollAsync(context, page);
        Assert.AreEqual("figures 2", context.Api.Calls[^1]);
        Assert.AreEqual("1,002.3", GetCells(page, 2)[5]);

        context.Api.Figures = figures;
        await PollAsync(context, page);
        Assert.AreEqual("figures 2", context.Api.Calls[^1]);
        await PollAsync(context, page);
        Assert.AreEqual("list 0 10", context.Api.Calls[^1]);
        Assert.HasCount(3, context.Api.Calls.Where(call => call.StartsWith("figures", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task SeriesThatIsCancelledBetweenTheRequestsMakesBothReadAgain()
    {
        await using var context = CreateContext(3, 2, 1);
        var figures = context.Api.Figures!;
        context.Api.Figures = (ids, token) =>
        {
            if (!ids.Contains(2))
            {
                return figures(ids, token);
            }

            list.RemoveAt(1);
            throw TestData.SeriesNotFound();
        };

        var page = context.RenderPage<SeriesFiguresPage>();

        page.WaitForAssertion(() => Assert.AreEqual("1,001.3", GetCells(page, 1)[5]));
        CollectionAssert.AreEqual(
            new List<string> { "list 0 10", "figures 3 2 1", "list 0 10", "figures 3 1" }, context.Api.Calls.ToList());
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    public async Task TicksAreKeptOverThePagesAndLimitTheComparison()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 12).Reverse().Select(id => (long)id)]);
        var page = context.RenderPage<SeriesFiguresPage>();
        Assert.IsTrue(GetCompare(page).IsDisabled());

        await TickAsync(page, 12);
        Assert.IsTrue(GetCompare(page).IsDisabled());
        await GoToAsync(page, 2);
        await TickAsync(page, 1);
        Assert.IsFalse(GetCompare(page).IsDisabled());

        await GoToAsync(page, 1);
        Assert.IsTrue(GetTick(page, 12).IsChecked());
        for (var id = 11; id >= 4; id--)
        {
            await TickAsync(page, id);
        }

        Assert.IsFalse(GetCompare(page).IsDisabled());
        await TickAsync(page, 3);
        Assert.IsTrue(GetCompare(page).IsDisabled());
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
        await PollAsync(context, page);
        Assert.HasCount(1, context.Api.Calls.Where(call => call == "figures 3 1"));

        page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == "Refresh").Click();
        page.WaitForAssertion(() => Assert.HasCount(2, context.Api.Calls.Where(call => call == "figures 3 1")));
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
        Assert.AreEqual("figures 3 1", context.Api.Calls[^1]);
        Assert.IsFalse(GetTick(page, 2).IsChecked());

        // Nothing is left to compare with.
        list.RemoveAt(1);
        page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == "Refresh").Click();

        page.WaitForAssertion(() =>
            Assert.Contains("Fewer than two of the selected series are left", page.Find(".mud-dialog").TextContent));
        Assert.IsTrue(GetCompare(page).IsDisabled());
    }

    [TestMethod]
    public async Task PageThatIsGoneIsReplacedByTheLastOne()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 25).Reverse().Select(id => (long)id)]);
        var page = context.RenderPage<SeriesFiguresPage>();
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(3));
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 1)));

        list = list[..15];
        await PollAsync(context, page);

        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 11)));
        Assert.HasCount(5, page.FindAll("tbody tr"));
        Assert.IsEmpty(context.History.Entries);
    }

    /// <summary>The slow part is the read of the figures.</summary>
    [TestMethod]
    public async Task FiguresOfAPageThatWasLeftAreDropped()
    {
        await using var context = CreateContext([.. Enumerable.Range(1, 12).Reverse().Select(id => (long)id)]);
        var page = context.RenderPage<SeriesFiguresPage>();
        var late = new TaskCompletionSource<SeriesComparisonDto>();
        context.Api.Figures = (ids, _) => ids.Contains(1) ? late.Task : Task.FromResult(Compare(ids));
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(2));
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(1));

        await page.InvokeAsync(() => late.SetResult(Compare([2, 1])));

        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 12)));
        Assert.HasCount(10, page.FindAll("tbody tr"));
        Assert.AreEqual("80.3%", GetCells(page, 12)[4]);
    }

    private UiTestContext CreateContext(params long[] ids)
    {
        list = [.. ids.Select(id => TestData.CreateSeries(id, SeriesStates.Completed))];
        var context = new UiTestContext();
        context.Api.SeriesList = (skip, take, _) =>
            Task.FromResult(new PagedListDto<SeriesDto>([.. list.Skip(skip).Take(take)], list.Count));
        context.Api.Series = (id, _) => Task.FromResult(Get(id));
        context.Api.Figures = (asked, _) => Task.FromResult(Compare(asked));
        return context;
    }

    private SeriesDto Get(long id) => list.Find(series => series.Id == id) ?? throw TestData.SeriesNotFound();

    private SeriesComparisonDto Compare(
        IReadOnlyList<long> ids, Func<SeriesFiguresDto, SeriesFiguresDto>? change = null) =>
        new(true, [.. ids.Select(id => TestData.CreateFigures(Get(id))).Select(figures => change?.Invoke(figures) ?? figures)]);

    /// <summary>Lets the page read again and waits for the end of the read.</summary>
    private static async Task PollAsync(UiTestContext context, IRenderedComponent<MainLayout> page)
    {
        var before = context.Api.Calls.Count;
        context.Clock.Advance(Poller.Interval);
        Assert.IsTrue(SpinWait.SpinUntil(() => context.Api.Calls.Count > before, TimeSpan.FromSeconds(30)));
        // The read is one piece of work of the renderer; this one comes after it.
        await page.InvokeAsync(() => { });
    }

    private static async Task GoToAsync(IRenderedComponent<MainLayout> page, int number)
    {
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(number));
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, number == 1 ? 12 : 1)));
    }

    private static IElement GetRow(IRenderedComponent<MainLayout> page, long id) =>
        page.FindAll("tbody tr").Single(row => row.QuerySelectorAll("td").ElementAtOrDefault(1)?.TextContent == $"{id}");

    /// <summary>Without the box.</summary>
    private static List<string> GetCells(IRenderedComponent<MainLayout> page, long id) =>
        [.. GetRow(page, id).QuerySelectorAll("td").Skip(1).Select(cell => cell.TextContent.Trim())];

    private static IElement GetTick(IRenderedComponent<MainLayout> page, long id) => GetRow(page, id).QuerySelector("input")!;

    private static Task TickAsync(IRenderedComponent<MainLayout> page, long id) => GetTick(page, id).ChangeAsync(true);

    private static IElement GetCompare(IRenderedComponent<MainLayout> page) =>
        page.FindAll("button").Single(button => button.TextContent.Trim() == "Compare selected");
}
