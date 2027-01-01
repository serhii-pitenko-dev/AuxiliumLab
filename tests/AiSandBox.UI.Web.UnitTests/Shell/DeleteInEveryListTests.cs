using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Features.Series.Executions;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Training.List;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Shell;

/// <summary>
/// AC-1, AC-3 and AC-6 of spec 0021 in each of the four lists, because every page connects the parts itself. The rows of the fake
/// server are in <see cref="ids"/>, highest first.
/// </summary>
[TestClass]
public sealed class DeleteInEveryListTests
{
    private const string Trainings = nameof(Trainings);
    private const string Executions = nameof(Executions);
    private const string LiveRuns = nameof(LiveRuns);
    private const string Figures = nameof(Figures);
    private const string Recordings = nameof(Recordings);
    private const string WholePage = "Select all rows of this page";

    private const long SeriesOfRecordings = 500;

    /// <summary>The largest page of all lists.</summary>
    private const int Rows = 35;

    private List<long> ids = [.. Enumerable.Range(1, Rows).Reverse().Select(id => (long)id)];
    private string seriesState = SeriesStates.Completed;

    /// <summary>What a deletion of this row is answered with instead of being carried out. Null: it is carried out.</summary>
    private Func<long, ApiException?> fails = _ => null;

    /// <summary>No read is answered.</summary>
    private bool isDown;

    [TestMethod]
    [DataRow(Trainings)]
    [DataRow(Executions)]
    [DataRow(LiveRuns)]
    [DataRow(Figures)]
    [DataRow(Recordings)]
    public async Task TicksCountOnAllPagesAndFollowOnlyRowsThatExist(string list)
    {
        await using var context = CreateContext();
        var page = await RenderAsync(context, list);
        var size = page.FindAll($"input[aria-label^='{GetLabel(list, null)}']").Count;
        Assert.IsLessThan(Rows, size);

        page.GetInput(WholePage).Change(true);
        AssertSelected(page, size);
        page.GetInput(GetLabel(list, Rows)).Change(false);
        AssertSelected(page, size - 1);
        page.Find("[aria-label='Page 2']").Click();
        page.WaitForAssertion(() => page.GetInput(GetLabel(list, 1)));
        page.GetInput(WholePage).Change(true);
        AssertSelected(page, Rows - 1);
        page.GetInput(WholePage).Change(false);
        AssertSelected(page, size - 1);

        page.Click($"Select all {Rows}");
        page.WaitForAssertion(() => AssertSelected(page, Rows));
        ids.Insert(0, Rows + 1);
        ids.Remove(3);
        await ReadAgainAsync(context, page, list);
        page.WaitForAssertion(() => AssertSelected(page, Rows - 1));

        page.Click("Clear selection");
        AssertSelected(page, 0);
        Assert.IsTrue(page.GetButton("Delete selected").HasAttribute("disabled"));
    }

    /// <summary>The row reacts to a click beside the box, so the test would notice when the box passed its click on.</summary>
    [TestMethod]
    [DataRow(Trainings)]
    [DataRow(Executions)]
    [DataRow(Figures)]
    [DataRow(Recordings)]
    public async Task ClickOnTheBoxDoesNotOpenTheRow(string list)
    {
        await using var context = CreateContext();
        var page = await RenderAsync(context, list);
        var before = GetOpened(context, page);

        try
        {
            page.GetInput(GetLabel(list, Rows)).Click();
        }
        catch (MissingEventHandlerException)
        {
            // Nothing listens to it: the row does not get it.
        }

        Assert.AreEqual(before, GetOpened(context, page));
        page.GetInput(GetLabel(list, Rows)).Closest("tr")!.Children[1].Click();
        page.WaitForAssertion(() => Assert.AreNotEqual(before, GetOpened(context, page)));
    }

    /// <summary>40 at once, on two pages, each sent once.</summary>
    [TestMethod]
    [DataRow(Trainings)]
    [DataRow(Executions)]
    [DataRow(LiveRuns)]
    [DataRow(Figures)]
    [DataRow(Recordings)]
    public async Task AllOfTheListAreDeletedOnceNewestFirst(string list)
    {
        ids = [.. Enumerable.Range(1, 40).Reverse().Select(id => (long)id)];
        await using var context = CreateContext();
        var page = await RenderAsync(context, list);
        page.Click("Select all 40");
        page.WaitForAssertion(() => AssertSelected(page, 40));

        Delete(page);

        // Only a warning or an error is in the history.
        page.WaitForAssertion(() => Assert.MatchesRegex("40 (trainings|series|recordings) are deleted\\.", page.Markup));
        Assert.IsEmpty(context.History.Entries);
        Assert.AreSequenceEqual(
            Enumerable.Range(1, 40).Reverse().Select(id => GetCall(list, id)), GetDeletions(context));
        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll("input[aria-label^='Select ']:not([disabled])")));
    }

    /// <summary>
    /// The deletion of the second one is not carried out, so its row is still there. Nothing is sent again when the server is back.
    /// </summary>
    [TestMethod]
    [DataRow(Trainings)]
    [DataRow(Executions)]
    [DataRow(Figures)]
    [DataRow(Recordings)]
    public async Task AfterALossTheSecondAndTheThirdStayTickedAndAreNotSentAgain(string list)
    {
        await using var context = CreateContext();
        var page = await RenderAsync(context, list);
        Tick(page, list, 35, 34, 33);
        fails = id => id == 34 ? new ApiException(ErrorCodes.DatabaseNotReady, 503) : null;

        Delete(page);

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        Assert.Contains("1 was not tried.", context.History.Entries.Single().Text);
        Assert.Contains("It is not known whether", context.History.Entries.Single().Text);
        page.WaitForAssertion(() => AssertSelected(page, 2));
        await context.AdvanceAsync(page, 30);
        Assert.AreSequenceEqual([GetCall(list, 35), GetCall(list, 34)], GetDeletions(context));
        AssertSelected(page, 2);
        Assert.IsTrue(page.GetInput(GetLabel(list, 34)).HasAttribute("checked"));
        Assert.IsTrue(page.GetInput(GetLabel(list, 33)).HasAttribute("checked"));
        Assert.IsFalse(page.GetInput(GetLabel(list, 32)).HasAttribute("checked"));
    }

    /// <summary>
    /// The second deletion was carried out, but neither its answer nor the list comes. The bar stays until the list can be read; then
    /// the row that is gone loses its tick.
    /// </summary>
    [TestMethod]
    [DataRow(Trainings)]
    [DataRow(Executions)]
    [DataRow(Figures)]
    [DataRow(Recordings)]
    public async Task WhenTheListCannotBeReadEitherTheBarStaysUntilItCan(string list)
    {
        await using var context = CreateContext();
        var page = await RenderAsync(context, list);
        Tick(page, list, 35, 34, 33);
        fails = id =>
        {
            if (id != 34)
            {
                return null;
            }

            ids.Remove(34);
            isDown = true;
            return new ApiException(ApiException.NoAnswer);
        };

        Delete(page);
        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        await context.AdvanceAsync(page, 15);

        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".unavailable-bar")));
        AssertSelected(page, 2);

        isDown = false;
        await context.AdvanceAsync(page, 10);
        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".unavailable-bar")));
        page.WaitForAssertion(() => AssertSelected(page, 1));
        Assert.IsTrue(page.GetInput(GetLabel(list, 33)).HasAttribute("checked"));
        Assert.HasCount(2, GetDeletions(context));
    }

    /// <summary>The time of a command is over: its outcome is not known, and it is not repeated.</summary>
    [TestMethod]
    public async Task DeletionWithoutAnAnswerEndsAfterItsTimeAndIsNotRepeated()
    {
        await using var context = CreateContext();
        context.Api.TrainingCommand = async token => await TestData.NeverAsync<bool>(token);
        var page = await RenderAsync(context, Trainings);
        Tick(page, Trainings, 35, 34);

        Delete(page);
        page.WaitForAssertion(() => Assert.Contains("Deleting 1 of 2", page.Markup));
        await context.AdvanceAsync(page, 70);

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        Assert.StartsWith(
            "0 of 2 trainings are deleted. It is not known whether Training 35 is deleted", context.History.Entries.Single().Text);
        Assert.AreSequenceEqual(["cancel training 35"], GetDeletions(context));
        page.WaitForAssertion(() => AssertSelected(page, 2));
    }

    /// <summary>One is refused before the connection is lost: both are said, and only the lost one is not known.</summary>
    [TestMethod]
    public async Task RefusalAndLossAreBothSaid()
    {
        await using var context = CreateContext();
        var page = await RenderAsync(context, Trainings);
        Tick(page, Trainings, 35, 34, 33, 32);
        fails = id => id switch
        {
            35 => new ApiException(ErrorCodes.ModelInUse, 409) { PresetNames = ["Big"] },
            33 => new ApiException(ErrorCodes.DatabaseLost, 503),
            _ => null,
        };

        Delete(page);

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        var text = context.History.Entries.Single().Text;
        Assert.StartsWith("1 of 4 trainings is deleted. Training 35: ", text);
        Assert.Contains("Big", text);
        Assert.Contains("It is not known whether Training 33 is deleted", text);
        Assert.EndsWith("1 was not tried.", text);
        Assert.HasCount(3, GetDeletions(context));
        page.WaitForAssertion(() => AssertSelected(page, 3));
    }

    /// <summary>Somebody resumes the series between two deletions: the rest is refused and stays.</summary>
    [TestMethod]
    public async Task RecordingsOfAResumedSeriesAreRefused()
    {
        await using var context = CreateContext();
        var page = await RenderAsync(context, Recordings);
        Tick(page, Recordings, 35, 34, 33);
        fails = id =>
        {
            if (id == 35)
            {
                return null;
            }

            seriesState = SeriesStates.Running;
            return new ApiException(ErrorCodes.SeriesStateConflict, 409);
        };

        Delete(page);

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        Assert.StartsWith("1 of 3 recordings is deleted. Episode 34, Episode 33: ", context.History.Entries.Single().Text);
        page.WaitForAssertion(() => AssertSelected(page, 2));
        page.WaitForAssertion(() => Assert.IsTrue(page.GetButton("Delete selected").HasAttribute("disabled")));
    }

    /// <summary>Another series on the page of the recordings is another list, also for what is still on its way.</summary>
    [TestMethod]
    public async Task ChangeOfTheSeriesEndsTheDeletionAndTheReadOfAllIds()
    {
        await using var context = CreateContext();
        var all = new TaskCompletionSource<IReadOnlyList<ListedRowDto>>();
        context.Api.RecordingIds = (_, _) => all.Task;
        var page = await RenderAsync(context, Recordings);
        page.Click($"Select all {Rows}");
        await GoToRecordingsAsync(context, page, SeriesOfRecordings + 1);
        await page.InvokeAsync(() => all.SetResult([.. ids.Select(id => new ListedRowDto(id, null, null))]));
        AssertSelected(page, 0);

        var answer = new TaskCompletionSource();
        context.Api.DeleteRecording = _ => answer.Task;
        Tick(page, Recordings, 35, 34);
        Delete(page);
        page.WaitForAssertion(() => Assert.Contains("Deleting 1 of 2", page.Markup));
        await GoToRecordingsAsync(context, page, SeriesOfRecordings);
        AssertSelected(page, 0);
        await page.InvokeAsync(() => answer.SetResult());

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        Assert.AreEqual(
            "1 of 2 recordings is deleted. The list was left, so 1 was not tried.", context.History.Entries.Single().Text);
        Assert.AreSequenceEqual([$"delete recording {SeriesOfRecordings + 1} 35"], GetDeletions(context));
        AssertSelected(page, 0);
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        var api = context.Api;
        api.Options = _ => Task.FromResult(TestData.Options);
        api.Trainings = (skip, take, _) => Answer(() => Page(skip, take, CreateTraining));
        api.SeriesList = (filter, skip, take, _) => Answer(() => filter.Unfinished == true
            ? new PagedListDto<SeriesDto>([], 0)
            : Page(skip, take, id => TestData.CreateSeries(id, SeriesStates.Completed)));
        api.FiguresList = (skip, take, _) => Answer(() => Page(
            skip, take, id => TestData.CreateFigures(TestData.CreateSeries(id, SeriesStates.Completed))));
        api.Series = (id, _) => Answer(() => TestData.CreateSeries(id, seriesState) with
        {
            Recording = new RecordingSettingsDto(), Recordings = ids.Count,
        });
        api.Recordings = (_, skip, take, _) => Answer(() => new RecordingListDto
        {
            Items = [.. ids.Skip(skip).Take(take).Select(CreateRecording)], Total = ids.Count, Maximum = 100, Matching = ids.Count,
        });
        // For the player of an opened recording.
        api.Map = (_, token) => TestData.NeverAsync<ViewedMapDto>(token);
        api.Steps = (_, _, token) => TestData.NeverAsync<PagedListDto<ViewedStepDto>>(token);
        api.ActorSteps = (_, token) => TestData.NeverAsync<PagedListDto<ViewedStepDto>>(token);
        api.TrainingCommand = api.SeriesCommand = api.DeleteRecording = _ =>
        {
            var id = long.Parse(api.Calls[^1].Split(' ')[^1], System.Globalization.CultureInfo.InvariantCulture);
            if (fails(id) is { } failure)
            {
                return Task.FromException(failure);
            }

            ids.Remove(id);
            return Task.CompletedTask;
        };
        return context;
    }

    private Task<T> Answer<T>(Func<T> get) =>
        isDown ? Task.FromException<T>(new ApiException(ApiException.NoAnswer)) : Task.FromResult(get());

    private PagedListDto<T> Page<T>(int skip, int take, Func<long, T> create) =>
        new([.. ids.Skip(skip).Take(take).Select(create)], ids.Count);

    private static async Task<IRenderedComponent<MainLayout>> RenderAsync(UiTestContext context, string list)
    {
        if (list == Recordings)
        {
            var recordings = context.RenderPage<RecordingsPage>();
            await GoToRecordingsAsync(context, recordings, SeriesOfRecordings);
            return recordings;
        }

        var page = list switch
        {
            Trainings => context.RenderPage<TrainingsPage>(),
            Figures => context.RenderPage<SeriesFiguresPage>(),
            _ => context.RenderPage<ExecutionsPage>(),
        };
        if (list == LiveRuns)
        {
            page.Click("Live runs");
        }

        page.WaitForAssertion(() => Assert.IsNotEmpty(page.GetInputs(GetLabel(list, 35))));
        return page;
    }

    private static async Task GoToRecordingsAsync(UiTestContext context, IRenderedComponent<MainLayout> page, long series)
    {
        var navigation = context.Services.GetRequiredService<NavigationManager>();
        await page.InvokeAsync(() => navigation.NavigateTo(Routes.GetRecordings(series)));
        page.WaitForAssertion(() => Assert.Contains($"Series {series}", page.Find("h2").TextContent));
        page.WaitForAssertion(() => Assert.IsNotEmpty(page.GetInputs(GetLabel(Recordings, 35))));
    }

    /// <summary>The figures are not polled: they are read again with the button.</summary>
    private static async Task ReadAgainAsync(UiTestContext context, IRenderedComponent<MainLayout> page, string list)
    {
        if (list == Figures)
        {
            page.Click("Refresh");
        }

        await context.AdvanceAsync(page, 5);
    }

    private static string GetLabel(string list, long? id) => list switch
    {
        Trainings => "Select training ",
        Recordings => "Select episode ",
        _ => "Select series ",
    } + (id is null ? "" : list == Trainings ? $"Training {id}" : $"{id}");

    private static string GetCall(string list, long id) => list switch
    {
        Trainings => $"cancel training {id}",
        Recordings => $"delete recording {SeriesOfRecordings} {id}",
        _ => $"cancel {id}",
    };

    private static string[] GetDeletions(UiTestContext context) =>
    [
        .. context.Api.Calls.Where(call => call.StartsWith("cancel", StringComparison.Ordinal)
            || call.StartsWith("delete", StringComparison.Ordinal)),
    ];

    /// <summary>The address and the opened panels.</summary>
    private static (string Address, int Panels) GetOpened(UiTestContext context, IRenderedComponent<MainLayout> page) => (
        context.Services.GetRequiredService<NavigationManager>().Uri,
        page.FindComponents<SeriesCard>().Count + page.FindComponents<FiguresPanel>().Count);

    private static void Tick(IRenderedComponent<MainLayout> page, string list, params long[] rows)
    {
        foreach (var id in rows)
        {
            page.GetInput(GetLabel(list, id)).Change(true);
        }

        AssertSelected(page, rows.Length);
    }

    private static void Delete(IRenderedComponent<MainLayout> page)
    {
        page.Click("Delete selected");
        page.WaitForElement(".mud-dialog");
        page.ClickDialog("Delete");
    }

    private static void AssertSelected(IRenderedComponent<MainLayout> page, int count) =>
        Assert.Contains($">{count} selected<", page.Markup);

    private static TrainingSummaryDto CreateTraining(long id) => new()
    {
        Id = id,
        Name = $"Training {id}",
        Experiment = null,
        State = TrainingStates.Completed,
        Sides = [ActorSides.Hero],
        CurrentStage = null,
        Created = TestData.Now,
        RunningSeconds = 0,
        Points = 0,
        Queue = null,
    };

    private static RecordingSummaryDto CreateRecording(long number) => new()
    {
        Episode = (int)number,
        Outcome = "ExitReached",
        CaughtBy = null,
        Turns = 20,
        Steps = 40,
        AllSteps = 40,
        BlockedSteps = 3,
        ShortestPath = 7,
        Seed = 5,
        Saved = TestData.Now,
    };
}
