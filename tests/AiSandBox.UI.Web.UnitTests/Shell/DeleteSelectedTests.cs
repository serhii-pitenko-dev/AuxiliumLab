using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Features.Series.Executions;
using AiSandBox.UI.Web.Features.Training.List;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Shell;

/// <summary>Requirements 2 to 5 of spec 0021: the ticks of a list and the deletion of the ticked rows.</summary>
[TestClass]
public sealed class DeleteSelectedTests
{
    private const string WholePage = "Select all rows of this page";

    private List<TrainingSummaryDto> trainings = [];

    [TestMethod]
    public async Task TicksStayOnAllPagesUntilTheRowIsGone()
    {
        await using var context = CreateContext(25);
        var page = context.RenderPage<TrainingsPage>();

        page.GetInput(WholePage).Change(true);
        page.Find("[aria-label='Page 2']").Click();
        page.WaitForAssertion(() => Assert.HasCount(5, page.GetRows(".mud-table")));
        page.GetInput("Select training Training 5").Change(true);
        AssertSelected(page, 21);
        Assert.EndsWith("/", context.Services.GetRequiredService<NavigationManager>().Uri);

        trainings.RemoveAll(training => training.Id is 24 or 5);
        trainings.Insert(0, Create(26));
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => AssertSelected(page, 19));

        page.Click("Clear selection");
        AssertSelected(page, 0);
        Assert.IsTrue(page.GetButton("Delete selected").HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task SelectAllTakesTheRowsOfOneMomentOrNone()
    {
        await using var context = CreateContext(25);
        var fails = true;
        context.Api.TrainingIds = _ => fails
            ? Task.FromException<IReadOnlyList<ListedRowDto>>(new ApiException(ErrorCodes.Unexpected, 500))
            : Task.FromResult<IReadOnlyList<ListedRowDto>>([.. trainings.Select(ListedRows.Of)]);
        var page = context.RenderPage<TrainingsPage>();

        page.Click("Select all 25");
        page.WaitForAssertion(() => Assert.IsNotEmpty(context.History.Entries));
        AssertSelected(page, 0);

        fails = false;
        page.Click("Select all 25");
        page.WaitForAssertion(() => AssertSelected(page, 25));

        trainings.Insert(0, Create(26));
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.IsTrue(page.HasButton("Select all 26")));
        AssertSelected(page, 25);
    }

    /// <summary>Training 7 is one of the ten that are listed, Training 1 is not.</summary>
    [TestMethod]
    public async Task DialogNamesTenAndEveryUnfinishedOne()
    {
        await using var context = CreateContext(12);
        trainings[5] = trainings[5] with { State = TrainingStates.Running };
        trainings[^1] = trainings[^1] with { State = TrainingStates.Queued };
        var page = context.RenderPage<TrainingsPage>();
        page.GetInput(WholePage).Change(true);

        page.Click("Delete selected");

        var text = page.WaitForElement(".mud-dialog").TextContent;
        Assert.Contains("Delete 12 trainings?", text);
        Assert.AreSequenceEqual(
            [.. Enumerable.Range(3, 10).Reverse().Select(id => $"Training {id}"), "and 2 more"],
            page.FindAll(".mud-dialog li").Select(item => item.TextContent));
        Assert.Contains("Not finished: Training 7 (Running), Training 1 (Queued).", text);
        page.ClickDialog("Back");
        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.IsEmpty(GetDeletions(context));
        AssertSelected(page, 12);
    }

    /// <summary>
    /// Both clicks come before the page is drawn again. Behind the open dialog a row is added and a ticked one disappears.
    /// </summary>
    [TestMethod]
    public async Task ConfirmedRowsAreSentOnceNewestFirst()
    {
        await using var context = CreateContext(3);
        context.Api.TrainingCommand = _ => RemoveAsked(context);
        var page = context.RenderPage<TrainingsPage>();
        page.GetInput(WholePage).Change(true);

        var click = page.FindComponent<SelectionBar>().Instance.OnDelete;
        await page.InvokeAsync(() =>
        {
            _ = click.InvokeAsync();
            _ = click.InvokeAsync();
        });
        page.WaitForElement(".mud-dialog");
        Assert.HasCount(1, page.FindAll(".mud-dialog"));
        trainings.RemoveAll(training => training.Id == 2);
        trainings.Insert(0, Create(4));
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => AssertSelected(page, 2));
        page.ClickDialog("Delete");

        page.WaitForAssertion(() => Assert.Contains("3 trainings are deleted.", page.Markup));
        Assert.AreSequenceEqual(["cancel training 3", "cancel training 2", "cancel training 1"], GetDeletions(context));
        page.WaitForAssertion(() => Assert.HasCount(1, page.GetRows(".mud-table")));
        AssertSelected(page, 0);
    }

    [TestMethod]
    public async Task RefusedOneStaysTickedAndAMissingOneCountsAsDeleted()
    {
        await using var context = CreateContext(3);
        context.Api.TrainingCommand = _ => context.Api.Calls[^1] switch
        {
            "cancel training 3" => Task.FromException(new ApiException(ErrorCodes.TrainingNotFound, 404)),
            "cancel training 2" => Task.FromException(
                new ApiException(ErrorCodes.ModelInUse, 409) { PresetNames = ["Big"] }),
            _ => Task.CompletedTask,
        };
        var page = context.RenderPage<TrainingsPage>();
        page.GetInput(WholePage).Change(true);

        Delete(page);

        page.WaitForAssertion(() => Assert.IsNotEmpty(context.History.Entries));
        var message = GetMessage(context);
        Assert.StartsWith("2 of 3 trainings are deleted. Training 2: ", message);
        Assert.Contains("Big", message);
        Assert.HasCount(3, GetDeletions(context));
        page.WaitForAssertion(() => AssertSelected(page, 1));
    }

    /// <summary>The second one was deleted, but its answer is lost.</summary>
    [TestMethod]
    [DataRow(ApiException.NoAnswer, null)]
    [DataRow(ErrorCodes.DatabaseLost, 503)]
    public async Task NothingIsSentAfterALoss(string code, int? status)
    {
        await using var context = CreateContext(3);
        context.Api.TrainingCommand = async _ =>
        {
            var isSecond = context.Api.Calls[^1] == "cancel training 2";
            await RemoveAsked(context);
            if (isSecond)
            {
                throw new ApiException(code, status);
            }
        };
        var page = context.RenderPage<TrainingsPage>();
        page.GetInput(WholePage).Change(true);

        Delete(page);

        page.WaitForAssertion(() => Assert.AreEqual(
            "1 of 3 trainings is deleted. It is not known whether Training 2 is deleted: the server or the database was lost. "
            + "1 was not tried.",
            GetMessage(context)));
        Assert.AreSequenceEqual(["cancel training 3", "cancel training 2"], GetDeletions(context));
        page.WaitForAssertion(() => AssertSelected(page, 1));
        Assert.IsTrue(page.GetInput("Select training Training 1").HasAttribute("checked"));
    }

    [TestMethod]
    public async Task LeavingThePageSendsNoFurtherOne()
    {
        await using var context = CreateContext(3);
        var answer = new TaskCompletionSource();
        context.Api.TrainingCommand = _ => answer.Task;
        var page = context.RenderPage<TrainingsPage>();
        page.GetInput(WholePage).Change(true);
        Delete(page);
        page.WaitForAssertion(() => Assert.Contains("Deleting 1 of 3", page.Markup));
        Assert.IsTrue(page.GetButton("Delete selected").HasAttribute("disabled"));

        await context.DisposeComponentsAsync();
        answer.SetResult();

        await WaitUntilAsync(() => context.History.Entries.Count > 0);
        Assert.AreEqual("1 of 3 trainings is deleted. The list was left, so 2 were not tried.", GetMessage(context));
        Assert.AreSequenceEqual(["cancel training 3"], GetDeletions(context));
    }

    [TestMethod]
    public async Task EachListOfExecutionsHasItsOwnTicks()
    {
        await using var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.SeriesList = (filter, _, _, _) =>
        {
            SeriesDto[] rows = [TestData.CreateSeries(filter.Origin == SeriesOrigins.LiveRun ? 7 : 16, SeriesStates.Completed)];
            return Task.FromResult(new PagedListDto<SeriesDto>(rows, 1));
        };
        var page = context.RenderPage<ExecutionsPage>();
        page.GetInput("Select series 16").Change(true);
        AssertSelected(page, 1);

        page.Click("Live runs");
        page.WaitForAssertion(() => page.GetInput("Select series 7"));
        AssertSelected(page, 0);

        page.Click("Series runs");
        page.WaitForAssertion(() => page.GetInput("Select series 16"));
        AssertSelected(page, 1);
        Delete(page);
        page.WaitForAssertion(() => Assert.Contains("cancel 16", context.Api.Calls));
        Assert.DoesNotContain("cancel 7", context.Api.Calls);
    }

    [TestMethod]
    public async Task RecordingsAreTickedBySeriesAndEpisode()
    {
        var running = false;
        await using var context = new UiTestContext();
        SeriesDto Get(long id) => TestData.CreateSeries(id, running ? SeriesStates.Running : SeriesStates.Completed) with
        {
            Recording = new RecordingSettingsDto(), Recordings = 2,
        };
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Series = (id, _) => Task.FromResult(Get(id));
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([Get(17), Get(16)], 2));
        context.Api.Recordings = (_, _, _, _) => Task.FromResult(
            new RecordingListDto { Items = [CreateRecording(3)], Total = 1, Maximum = 100, Matching = 1 });
        var page = context.RenderPage<RecordingsPage>();
        var navigation = context.Services.GetRequiredService<NavigationManager>();
        await page.InvokeAsync(() => navigation.NavigateTo(Routes.GetRecordings(16)));
        page.WaitForAssertion(() => page.GetInput("Select episode 3"));
        page.GetInput("Select episode 3").Change(true);
        AssertSelected(page, 1);

        await page.InvokeAsync(() => navigation.NavigateTo(Routes.GetRecordings(17)));
        page.WaitForAssertion(() => page.GetInput("Select episode 3"));
        AssertSelected(page, 0);

        page.GetInput("Select episode 3").Change(true);
        Delete(page);
        page.WaitForAssertion(() => Assert.Contains("delete recording 17 3", context.Api.Calls));
        Assert.DoesNotContain("delete recording 16 3", context.Api.Calls);

        running = true;
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.Contains("Not while the series is running", page.Markup));
    }

    private UiTestContext CreateContext(int count)
    {
        trainings = [.. Enumerable.Range(1, count).Reverse().Select(id => Create(id))];
        var context = new UiTestContext();
        context.Api.Trainings = (skip, take, _) => Task.FromResult(
            new PagedListDto<TrainingSummaryDto>([.. trainings.Skip(skip).Take(take)], trainings.Count));
        return context;
    }

    private Task RemoveAsked(UiTestContext context)
    {
        trainings.RemoveAll(training => context.Api.Calls[^1] == $"cancel training {training.Id}");
        return Task.CompletedTask;
    }

    private static void Delete(IRenderedComponent<MainLayout> page)
    {
        page.Click("Delete selected");
        page.WaitForElement(".mud-dialog");
        page.ClickDialog("Delete");
    }

    private static void AssertSelected(IRenderedComponent<MainLayout> page, int count) =>
        Assert.Contains($">{count} selected<", page.Markup);

    private static string GetMessage(UiTestContext context) => context.History.Entries.Single().Text;

    private static string[] GetDeletions(UiTestContext context) =>
        [.. context.Api.Calls.Where(call => call.StartsWith("cancel", StringComparison.Ordinal))];

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 500 && !condition(); attempt++)
        {
            await Task.Delay(10);
        }
    }

    private static TrainingSummaryDto Create(long id) => new()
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

    private static RecordingSummaryDto CreateRecording(int number) => new()
    {
        Episode = number,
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
