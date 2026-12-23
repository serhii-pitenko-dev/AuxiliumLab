using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series.Executions;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Series.Executions;

/// <summary>Requirement 16 of spec 0005.</summary>
[TestClass]
public sealed class ExecutionsPageTests
{
    private List<SeriesDto> list = [];

    [TestMethod]
    [DataRow(SeriesStates.Queued, "Stop,Cancel")]
    [DataRow(SeriesStates.Running, "Stop,Cancel")]
    [DataRow(SeriesStates.Stopped, "Resume,Cancel")]
    [DataRow(SeriesStates.Interrupted, "Resume,Stop,Cancel")]
    [DataRow(SeriesStates.Completed, "Cancel")]
    [DataRow(SeriesStates.Failed, "Cancel")]
    public async Task RowHasTheButtonsOfItsState(string state, string expected)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, state));

        var page = context.RenderPage<ExecutionsPage>();

        Assert.AreEqual(expected, string.Join(',', GetButtons(page, 16).Select(GetText)));
    }

    [TestMethod]
    public async Task StopIsSentAtOnceAndTheListReadAgain()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Running));
        var answer = new TaskCompletionSource();
        context.Api.SeriesCommand = _ => answer.Task;
        var page = context.RenderPage<ExecutionsPage>();

        Click(page, 16, "Stop");

        CollectionAssert.AreEqual(new List<string> { "list 0 20", "stop 16" }, context.Api.Calls.ToList());
        Assert.IsTrue(GetButtons(page, 16).All(button => button.IsDisabled()));
        Assert.HasCount(1, GetRow(page, 16).QuerySelectorAll("[aria-label=Busy]"));

        list = [TestData.CreateSeries(16, SeriesStates.Stopped)];
        answer.SetResult();

        page.WaitForAssertion(() => Assert.AreEqual("Resume,Cancel", GetButtonTexts(page, 16)));
        Assert.IsFalse(GetButtons(page, 16).Any(button => button.IsDisabled()));
        CollectionAssert.AreEqual(new List<string> { "list 0 20", "stop 16", "list 0 20" }, context.Api.Calls.ToList());
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    public async Task RefusedCommandIsShownInWordsAndTheListReadAgain()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Running));
        context.Api.SeriesCommand = _ => throw new ApiException(ErrorCodes.SeriesStateConflict, 409, "trace");
        var page = context.RenderPage<ExecutionsPage>();

        Click(page, 16, "Stop");

        var entry = context.History.Entries.Single();
        Assert.AreEqual("Series 16: " + ErrorTexts.Get(ErrorCodes.SeriesStateConflict), entry.Text);
        Assert.AreEqual("trace", entry.TraceId);
        page.WaitForAssertion(() => Assert.AreEqual("list 0 20", context.Api.Calls[^1]));
        Assert.IsFalse(GetButtons(page, 16).Any(button => button.IsDisabled()));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelIsSentOnlyAfterTheConfirmation(bool isConfirmed)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Completed));
        var page = context.RenderPage<ExecutionsPage>();

        Click(page, 16, "Cancel");

        Assert.Contains(
            "Cancel series 16? All its results and recordings will be deleted. This cannot be undone.",
            GetDialog(page).TextContent);
        Assert.HasCount(1, context.Api.Calls);

        list = [];
        ClickDialog(page, isConfirmed ? "Cancel series" : "Back");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.AreEqual(isConfirmed, context.Api.Calls.Contains("cancel 16"));
        page.WaitForAssertion(() => Assert.HasCount(isConfirmed ? 0 : 1, page.FindComponents<MudTr>()
            .Where(row => row.Instance.Item is SeriesRow).ToList()));
    }

    [TestMethod]
    [DataRow(null, "resume 16")]
    [DataRow("24", "resume 16 24")]
    public async Task ResumeSendsTheThreadsOrNone(string? threads, string expected)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Stopped));
        var page = context.RenderPage<ExecutionsPage>();

        Click(page, 16, "Resume");
        Assert.AreEqual("", GetDialog(page).QuerySelector("input")!.GetAttribute("value") ?? "");
        if (threads is not null)
        {
            await page.Find(".mud-dialog input").ChangeAsync(threads);
        }

        ClickDialog(page, "Resume");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.Contains(expected, context.Api.Calls);
    }

    [TestMethod]
    public async Task ResumeWithTooManyThreadsSendsNothing()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Stopped));
        var page = context.RenderPage<ExecutionsPage>();
        Click(page, 16, "Resume");

        await page.Find(".mud-dialog input").ChangeAsync("25");
        ClickDialog(page, "Resume");

        page.WaitForAssertion(() => Assert.Contains("Must be 1 to 24.", GetDialog(page).TextContent));
        Assert.DoesNotContain("resume 16 25", context.Api.Calls);
    }

    [TestMethod]
    public async Task ErrorOfTheServerIsShownUnderTheThreads()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Stopped));
        context.Api.SeriesCommand = _ => throw new ApiException(
            ErrorCodes.ValidationFailed,
            400,
            fieldErrors: new Dictionary<string, IReadOnlyList<string>> { ["threads"] = ["Only 8 now."] });
        var page = context.RenderPage<ExecutionsPage>();
        Click(page, 16, "Resume");

        await page.Find(".mud-dialog input").ChangeAsync("12");
        ClickDialog(page, "Resume");

        page.WaitForAssertion(() => Assert.Contains("Only 8 now.", GetDialog(page).TextContent));
        Assert.IsEmpty(context.History.Entries);

        // Another number can be sent.
        context.Api.SeriesCommand = _ => Task.CompletedTask;
        await page.Find(".mud-dialog input").ChangeAsync("8");
        ClickDialog(page, "Resume");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.Contains("resume 16 8", context.Api.Calls);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task StopAllAsksFirst(bool isConfirmed)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Running));
        var page = context.RenderPage<ExecutionsPage>();

        page.FindAll("button").Single(button => GetText(button) == "Stop all").Click();

        Assert.Contains("Stop all running, interrupted and queued series?", GetDialog(page).TextContent);
        Assert.DoesNotContain("stop all", context.Api.Calls);
        ClickDialog(page, isConfirmed ? "Stop all" : "Back");

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.AreEqual(isConfirmed, context.Api.Calls.Contains("stop all"));
    }

    [TestMethod]
    public async Task ClickOnARowOpensAndClosesItsCard()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Completed));
        var page = context.RenderPage<ExecutionsPage>();
        Assert.IsEmpty(page.FindComponents<SeriesCard>());

        await GetRow(page, 16).ClickAsync();

        var card = page.FindComponent<SeriesCard>();
        CollectionAssert.AreEqual(
            new List<string?> { "/recordings?series=16", "/statistics" },
            card.FindAll("a").Select(link => link.GetAttribute("href")).ToList());
        Assert.Contains("Recordings (12)", card.Markup);
        Assert.Contains("-9223372036854775808", card.Markup);

        // It stays open when the list is read again.
        list = [TestData.CreateSeries(16, SeriesStates.Completed) with { Recordings = 13 }];
        context.Clock.Advance(Poller.Interval);
        page.WaitForAssertion(() => Assert.Contains("Recordings (13)", page.FindComponent<SeriesCard>().Markup));

        await GetRow(page, 16).ClickAsync();
        Assert.IsEmpty(page.FindComponents<SeriesCard>());
    }

    [TestMethod]
    public async Task FailedAndInterruptedSeriesHaveAHint()
    {
        await using var context = CreateContext(
            TestData.CreateSeries(3, SeriesStates.Failed) with { FailureReason = "NoValidResult" },
            TestData.CreateSeries(2, SeriesStates.Interrupted),
            TestData.CreateSeries(1, SeriesStates.Running));

        var page = context.RenderPage<ExecutionsPage>();

        CollectionAssert.AreEqual(
            new List<string?>
            {
                "No episode has a valid result.",
                "It holds the queue until it is resumed, stopped or cancelled.",
            },
            page.FindComponents<MudTooltip>().Select(tooltip => tooltip.Instance.Text).ToList());
    }

    [TestMethod]
    public async Task PageThatIsGoneIsReplacedByTheLastOne()
    {
        await using var context = CreateContext(
            [.. Enumerable.Range(1, 45).Reverse().Select(id => TestData.CreateSeries(id, SeriesStates.Completed))]);
        var page = context.RenderPage<ExecutionsPage>();

        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(3));
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 5)));

        list = list[..25];
        context.Clock.Advance(Poller.Interval);

        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 21)));
        CollectionAssert.AreEqual(
            new List<string> { "list 0 20", "list 40 20", "list 40 20", "list 20 20" }, context.Api.Calls.ToList());
    }

    [TestMethod]
    public async Task LeavingThePageEndsItsReads()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Running));
        context.RenderPage<ExecutionsPage>();

        await context.DisposeComponentsAsync();
        context.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.HasCount(1, context.Api.Calls);
    }

    /// <summary>
    /// The answer of a read that began before the command is older than it, also when it comes last and the read did not obey
    /// its token.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AnswerFromBeforeACommandIsDropped(bool comesBeforeTheNewOne)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Running));
        var page = context.RenderPage<ExecutionsPage>();
        List<TaskCompletionSource<PagedListDto<SeriesDto>>> answers = [];
        context.Api.SeriesList = (_, _, _) =>
        {
            answers.Add(new TaskCompletionSource<PagedListDto<SeriesDto>>());
            return answers[^1].Task;
        };
        await page.InvokeAsync(() => context.Clock.Advance(Poller.Interval));
        Assert.HasCount(1, answers);

        Click(page, 16, "Stop");
        await AnswerAsync(0, SeriesStates.Running);
        page.WaitForAssertion(() => Assert.HasCount(2, answers));
        if (!comesBeforeTheNewOne)
        {
            // Another command while the new read is running.
            Click(page, 16, "Stop");
            await AnswerAsync(1, SeriesStates.Queued);
            page.WaitForAssertion(() => Assert.HasCount(3, answers));
        }

        Assert.AreEqual("Stop,Cancel", GetButtonTexts(page, 16));
        await AnswerAsync(answers.Count - 1, SeriesStates.Stopped);

        page.WaitForAssertion(() => Assert.AreEqual("Resume,Cancel", GetButtonTexts(page, 16)));
        Assert.DoesNotContain(SeriesStates.Queued, GetRow(page, 16).TextContent);

        // And then again five seconds after the end of the last read.
        var count = answers.Count;
        await page.InvokeAsync(() => context.Clock.Advance(Poller.Interval - TimeSpan.FromMilliseconds(1)));
        Assert.HasCount(count, answers);
        await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromMilliseconds(1)));
        Assert.HasCount(count + 1, answers);

        Task AnswerAsync(int read, string state) => page.InvokeAsync(() => answers[read].SetResult(
            new PagedListDto<SeriesDto>([TestData.CreateSeries(16, state)], 1)));
    }

    [TestMethod]
    public async Task AnswerForAPageThatWasLeftIsDropped()
    {
        await using var context = CreateContext(
            [.. Enumerable.Range(1, 45).Reverse().Select(id => TestData.CreateSeries(id, SeriesStates.Completed))]);
        var page = context.RenderPage<ExecutionsPage>();
        var old = new TaskCompletionSource<PagedListDto<SeriesDto>>();
        var now = context.Api.SeriesList!;
        context.Api.SeriesList = (skip, take, token) => skip == 20 ? old.Task : now(skip, take, token);
        await GoToAsync(2);
        await GoToAsync(3);

        await page.InvokeAsync(() => old.SetResult(new PagedListDto<SeriesDto>([.. list.Skip(20).Take(20)], 45)));

        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 5)));
        Assert.HasCount(5, page.FindAll("tbody tr"));

        Task GoToAsync(int number) =>
            page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(number));
    }

    /// <summary>Host answers with the options without its database, so they do not show that it is back.</summary>
    [TestMethod]
    public async Task ResumeDialogDoesNotRemoveTheBarOfTheDatabase()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Stopped));
        var page = context.RenderPage<ExecutionsPage>();
        var available = context.Api.SeriesList;
        context.Api.SeriesList = (_, _, _) => throw TestData.NotReady();
        for (var second = 0; second < 12; second++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        }

        var availability = context.Services.GetRequiredService<ServerAvailability>();
        page.WaitForAssertion(() => Assert.IsFalse(availability.IsAvailable));

        Click(page, 16, "Resume");
        page.WaitForAssertion(() => Assert.DoesNotContain("Reading the limits", GetDialog(page).TextContent));

        Assert.Contains("options", context.Api.Calls);
        Assert.IsFalse(availability.IsAvailable);
        Assert.AreEqual(ServerAvailability.UnavailableText, context.History.Entries.Single().Text);

        context.Api.SeriesList = available;
        await page.InvokeAsync(() => context.Clock.Advance(Poller.Interval));
        page.WaitForAssertion(() => Assert.IsTrue(availability.IsAvailable));
    }

    private UiTestContext CreateContext(params SeriesDto[] series)
    {
        list = [.. series];
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.SeriesList = (skip, take, _) =>
            Task.FromResult(new PagedListDto<SeriesDto>([.. list.Skip(skip).Take(take)], list.Count));
        return context;
    }

    private static IElement GetRow(IRenderedComponent<MainLayout> page, long id) =>
        page.FindAll("tbody tr").Single(row => row.QuerySelector("td")?.TextContent == $"{id}");

    private static IReadOnlyList<IElement> GetButtons(IRenderedComponent<MainLayout> page, long id) =>
        [.. GetRow(page, id).QuerySelectorAll("button")];

    private static string GetButtonTexts(IRenderedComponent<MainLayout> page, long id) =>
        string.Join(',', GetButtons(page, id).Select(GetText));

    private static string GetText(IElement element) => element.TextContent.Trim();

    private static IElement GetDialog(IRenderedComponent<MainLayout> page) => page.WaitForElement(".mud-dialog");

    // Not the asynchronous Click: it waits for the end of the command, which the test holds back.
    private static void Click(IRenderedComponent<MainLayout> page, long id, string button) =>
        GetButtons(page, id).Single(element => GetText(element) == button).Click();

    private static void ClickDialog(IRenderedComponent<MainLayout> page, string button) =>
        page.FindAll(".mud-dialog button").Single(element => GetText(element) == button).Click();
}
