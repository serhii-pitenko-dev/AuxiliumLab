using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series.Executions;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Series.Executions;

/// <summary>Requirement 16 of spec 0005.</summary>
[TestClass]
public sealed class ExecutionsPageTests
{
    private const string StartSimilar = "Start similar";

    /// <summary>The series runs.</summary>
    private List<SeriesDto> list = [];

    private List<SeriesDto> liveRuns = [];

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

        CollectionAssert.AreEqual(new List<string> { "list Series 0 20", "stop 16" }, GetCalls(context));
        Assert.IsTrue(GetButtons(page, 16).All(button => button.IsDisabled()));
        Assert.HasCount(1, GetRow(page, 16).QuerySelectorAll("[aria-label=Busy]"));

        list = [TestData.CreateSeries(16, SeriesStates.Stopped)];
        answer.SetResult();

        page.WaitForAssertion(() => Assert.AreEqual("Resume,Cancel", GetButtonTexts(page, 16)));
        Assert.IsFalse(GetButtons(page, 16).Any(button => button.IsDisabled()));
        CollectionAssert.AreEqual(new List<string> { "list Series 0 20", "stop 16", "list Series 0 20" }, GetCalls(context));
        Assert.IsEmpty(context.History.Entries);
    }

    /// <summary>Spec 0021, requirement 11.</summary>
    [TestMethod]
    [DataRow(SeriesStates.Queued, false, "/series/start?like=16")]
    [DataRow(SeriesStates.Failed, false, "/series/start?like=16")]
    [DataRow(SeriesStates.Completed, true, "/run?like=16")]
    public async Task StartSimilarOpensTheFormOfItsKindAndSendsNothing(string state, bool isLiveRun, string expected)
    {
        await using var context = CreateContext(isLiveRun ? [] : [TestData.CreateSeries(16, state)]);
        liveRuns = isLiveRun ? [TestData.CreateSeries(16, state)] : [];
        var page = context.RenderPage<ExecutionsPage>();
        if (isLiveRun)
        {
            page.Click("Live runs");
            page.WaitForAssertion(() => Assert.IsTrue(page.HasButton(StartSimilar)));
        }

        Click(page, 16, StartSimilar);

        Assert.EndsWith(expected, context.Services.GetRequiredService<NavigationManager>().Uri);
        Assert.IsTrue(context.Api.Calls.All(call => call.StartsWith("list", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task SeriesOnAReadyMapSaysWhyItCannotBeRepeated()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Completed) with
        {
            MapSource = new MapSourceDto(MapSourceDto.Recording, 3, 1, 0), BlockSharePercent = null,
        });
        var page = context.RenderPage<ExecutionsPage>();

        var button = page.GetButton(StartSimilar);

        Assert.IsTrue(button.IsDisabled());
        Assert.AreEqual(
            "A series on a ready map cannot be started here yet.", button.Closest("[title]")!.GetAttribute("title"));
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
        page.WaitForAssertion(() => Assert.AreEqual("list Series 0 20", GetCalls(context)[^1]));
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
        Assert.HasCount(1, GetCalls(context));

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

        Assert.Contains(
            "Stop all running, interrupted and queued series? This includes series runs and live runs. "
            + "Trainings go on: a training can only be cancelled, on its page.",
            GetDialog(page).TextContent);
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
            new List<string?> { "/recordings?series=16", "/statistics?compare=16" },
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
    [DataRow(5, "5 cells")]
    [DataRow(0, "own cell only")]
    [DataRow(-1, "whole map")]
    public async Task CardHasTheVisionRadiusInWords(int radius, string text)
    {
        await using var context = CreateContext(
            TestData.CreateSeries(16, SeriesStates.Completed) with { VisionRadius = radius });
        var page = context.RenderPage<ExecutionsPage>();

        await GetRow(page, 16).ClickAsync();

        Assert.Contains(text, page.FindComponent<SeriesCard>().Markup);
    }

    [TestMethod]
    [DataRow(SeriesStates.Queued)]
    [DataRow(SeriesStates.Running)]
    [DataRow(SeriesStates.Stopped)]
    [DataRow(SeriesStates.Interrupted)]
    [DataRow(SeriesStates.Failed)]
    public async Task SeriesThatIsNotCompletedCannotBeCompared(string state)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, state));
        var page = context.RenderPage<ExecutionsPage>();

        await GetRow(page, 16).ClickAsync();

        CollectionAssert.AreEqual(
            new List<string?> { "/recordings?series=16" },
            page.FindComponent<SeriesCard>().FindAll("a").Select(link => link.GetAttribute("href")).ToList());
    }

    [TestMethod]
    public async Task SwitchShowsSeriesRunsFirstAndThenLiveRuns()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Completed) with { Episodes = 1 });
        liveRuns = [TestData.CreateSeries(17, SeriesStates.Completed)];
        var page = context.RenderPage<ExecutionsPage>();
        AssertIds(page, 16);

        ClickSwitch(page, "Live runs");
        page.WaitForAssertion(() => AssertIds(page, 17));

        ClickSwitch(page, "Series runs");
        page.WaitForAssertion(() => AssertIds(page, 16));
        CollectionAssert.AreEqual(
            new List<string> { "list Series 0 20", "list LiveRun 0 20", "list Series 0 20" }, GetCalls(context));
    }

    [TestMethod]
    public async Task EmptyListSaysHowToFillIt()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<ExecutionsPage>();
        Assert.Contains("There are no series runs yet.", page.Markup);

        ClickSwitch(page, "Live runs");

        page.WaitForAssertion(() => Assert.Contains("There are no saved live runs yet.", page.Markup));
        Assert.HasCount(1, page.FindAll("tbody a[href='/run'], .mud-table a[href='/run']"));
    }

    [TestMethod]
    public async Task EachListKeepsItsPage()
    {
        await using var context = CreateContext(
            [.. Enumerable.Range(1, 45).Reverse().Select(id => TestData.CreateSeries(id, SeriesStates.Completed))]);
        liveRuns = [.. Enumerable.Range(101, 45).Reverse().Select(id => TestData.CreateSeries(id, SeriesStates.Completed))];
        var page = context.RenderPage<ExecutionsPage>();
        await GoToAsync(3);
        page.WaitForAssertion(() => AssertIds(page, 5, 4, 3, 2, 1));

        ClickSwitch(page, "Live runs");
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 145)));
        await GoToAsync(2);
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 125)));

        ClickSwitch(page, "Series runs");
        page.WaitForAssertion(() => AssertIds(page, 5, 4, 3, 2, 1));
        ClickSwitch(page, "Live runs");
        page.WaitForAssertion(() => Assert.IsNotNull(GetRow(page, 125)));
        Assert.AreEqual("list LiveRun 20 20", GetCalls(context)[^1]);

        Task GoToAsync(int number) =>
            page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(number));
    }

    [TestMethod]
    [DataRow(SeriesStates.Queued, true)]
    [DataRow(SeriesStates.Running, true)]
    [DataRow(SeriesStates.Interrupted, true)]
    [DataRow(SeriesStates.Stopped, false)]
    [DataRow(SeriesStates.Completed, false)]
    [DataRow(SeriesStates.Failed, false)]
    public async Task OtherListHasAMarkWhileASeriesInItIsUnfinished(string state, bool isMarked)
    {
        await using var context = CreateContext();
        liveRuns = [TestData.CreateSeries(17, state)];
        var page = context.RenderPage<ExecutionsPage>();
        AssertMark("Live runs", isMarked);
        AssertMark("Series runs", false);
        Assert.Contains("list LiveRun unfinished 0 1", context.Api.Calls);

        // The shown list never has it: its rows say the same.
        ClickSwitch(page, "Live runs");
        page.WaitForAssertion(() => AssertIds(page, 17));
        AssertMark("Live runs", false);
        AssertMark("Series runs", false);

        list = [TestData.CreateSeries(16, state)];
        await page.InvokeAsync(() => context.Clock.Advance(Poller.Interval));
        page.WaitForAssertion(() => AssertMark("Series runs", isMarked));
        list = [];
        await page.InvokeAsync(() => context.Clock.Advance(Poller.Interval));
        page.WaitForAssertion(() => AssertMark("Series runs", false));

        void AssertMark(string text, bool expected)
        {
            var button = page.FindComponents<MudToggleItem<SeriesTable>>().Single(item => GetText(item.Find("button")) == text);
            Assert.AreEqual(expected, button.FindComponent<MudBadge>().Instance.Visible);
            Assert.AreEqual(
                expected ? "A series in this list is running, queued or interrupted." : "",
                button.FindComponent<MudTooltip>().Instance.Text);
        }
    }

    /// <summary>The read of the list that was left is still running.</summary>
    [TestMethod]
    public async Task AnswerForTheListThatWasLeftIsDropped()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Completed));
        liveRuns = [TestData.CreateSeries(17, SeriesStates.Completed)];
        var page = context.RenderPage<ExecutionsPage>();
        var late = new TaskCompletionSource<PagedListDto<SeriesDto>>();
        var now = context.Api.SeriesList!;
        context.Api.SeriesList = (filter, skip, take, token) =>
            filter is { Origin: SeriesOrigins.LiveRun, Unfinished: null } ? late.Task : now(filter, skip, take, token);
        ClickSwitch(page, "Live runs");
        ClickSwitch(page, "Series runs");

        await page.InvokeAsync(() => late.SetResult(new PagedListDto<SeriesDto>([.. liveRuns], 1)));

        page.WaitForAssertion(() => Assert.HasCount(3, GetCalls(context)));
        AssertIds(page, 16);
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
            page.FindComponent<MudTable<SeriesRow>>().FindComponents<MudTooltip>()
                .Select(tooltip => tooltip.Instance.Text).ToList());
    }

    [TestMethod]
    [DataRow(QueueHolderDto.Training, "Mine", "Running", "Waiting for training Mine")]
    [DataRow(QueueHolderDto.Series, null, "Running", "Waiting for series 3")]
    [DataRow(QueueHolderDto.Series, null, "Interrupted", "Waiting for series 3: it is interrupted")]
    public async Task QueuedSeriesShowsWhatItWaitsFor(string kind, string? name, string state, string expected)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Queued) with
        {
            Queue = new QueuePlaceDto(2, new QueueHolderDto(kind, 3, name, state)),
        });

        var page = context.RenderPage<ExecutionsPage>();

        Assert.Contains(expected, GetRow(page, 16).TextContent);
        Assert.Contains("2 before it in the queue", GetRow(page, 16).TextContent);
    }

    [TestMethod]
    [DataRow(false, "PPO 30x30 b20 r5 #3")]
    [DataRow(true, "PPO 30x30 b20 r5 #3 (deleted)")]
    public async Task SeriesOfAModelShowsItsName(bool isDeleted, string expected)
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Completed) with
        {
            Brain = "TrainedModel", ModelId = 3, ModelName = "PPO 30x30 b20 r5 #3", ModelDeleted = isDeleted,
        });

        var page = context.RenderPage<ExecutionsPage>();

        Assert.AreEqual(expected, GetRow(page, 16).QuerySelectorAll("td")[3].TextContent.Trim());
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
            new List<string> { "list Series 0 20", "list Series 40 20", "list Series 40 20", "list Series 20 20" },
            GetCalls(context));
    }

    [TestMethod]
    public async Task LeavingThePageEndsItsReads()
    {
        await using var context = CreateContext(TestData.CreateSeries(16, SeriesStates.Running));
        context.RenderPage<ExecutionsPage>();

        await context.DisposeComponentsAsync();
        context.Clock.Advance(TimeSpan.FromMinutes(1));

        Assert.HasCount(1, GetCalls(context));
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
        context.Api.SeriesList = (filter, _, _, _) =>
        {
            if (filter.Unfinished == true)
            {
                return Task.FromResult(new PagedListDto<SeriesDto>([], 0));
            }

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
        context.Api.SeriesList = (filter, skip, take, token) =>
            skip == 20 ? old.Task : now(filter, skip, take, token);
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
        context.Api.SeriesList = (_, _, _, _) => throw TestData.NotReady();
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
        context.Api.SeriesList = (filter, skip, take, _) =>
        {
            var all = (filter.Origin == SeriesOrigins.LiveRun ? liveRuns : list)
                .Where(item => filter.Unfinished != true
                    || item.State is SeriesStates.Queued or SeriesStates.Running or SeriesStates.Interrupted)
                .ToList();
            return Task.FromResult(new PagedListDto<SeriesDto>([.. all.Skip(skip).Take(take)], all.Count));
        };
        return context;
    }

    /// <summary>Without the reads for the mark of the other list.</summary>
    private static List<string> GetCalls(UiTestContext context) =>
        [.. context.Api.Calls.Where(call => !call.Contains("unfinished", StringComparison.Ordinal))];

    private static void ClickSwitch(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll("[role=group] button").Single(button => GetText(button) == text).Click();

    /// <summary>Exactly these rows are shown, in this order.</summary>
    private static void AssertIds(IRenderedComponent<MainLayout> page, params long[] ids) =>
        CollectionAssert.AreEqual(
            ids,
            page.FindComponents<MudTr>().Select(row => row.Instance.Item).OfType<SeriesRow>()
                .Select(row => row.Series.Id).ToArray());

    private static IElement GetRow(IRenderedComponent<MainLayout> page, long id) =>
        page.FindAll("tbody tr").Single(row => row.QuerySelector("td:nth-child(2)")?.TextContent == $"{id}");

    /// <summary>Those of the commands on the series.</summary>
    private static IReadOnlyList<IElement> GetButtons(IRenderedComponent<MainLayout> page, long id) =>
        [.. GetRow(page, id).QuerySelectorAll("button").Where(button => GetText(button) != StartSimilar)];

    private static string GetButtonTexts(IRenderedComponent<MainLayout> page, long id) =>
        string.Join(',', GetButtons(page, id).Select(GetText));

    private static string GetText(IElement element) => element.TextContent.Trim();

    private static IElement GetDialog(IRenderedComponent<MainLayout> page) => page.WaitForElement(".mud-dialog");

    // Not the asynchronous Click: it waits for the end of the command, which the test holds back.
    private static void Click(IRenderedComponent<MainLayout> page, long id, string button) =>
        GetRow(page, id).QuerySelectorAll("button").Single(element => GetText(element) == button).Click();

    private static void ClickDialog(IRenderedComponent<MainLayout> page, string button) =>
        page.FindAll(".mud-dialog button").Single(element => GetText(element) == button).Click();
}
