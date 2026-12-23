using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Recordings;

/// <summary>Requirement 13 of spec 0005.</summary>
[TestClass]
public sealed class RecordingsPageTests
{
    private readonly TestEpisode episode = new(40);
    private SeriesDto series = TestData.CreateSeries(16, SeriesStates.Completed);
    private int recorded = 12;

    [TestMethod]
    public async Task ChosenSeriesOfTheAddressShowsItsRecordings()
    {
        await using var context = CreateContext();

        var page = Open(context, "/recordings?series=16");

        page.WaitForAssertion(() => Assert.Contains("12 of 100 recorded, 3,540 matching", page.Markup));
        Assert.Contains("Series 16 · Random · 12 recordings", page.Markup);
        Assert.HasCount(12, page.FindAll(".recordings-list tbody tr"));
        CollectionAssert.AreEqual(
            new List<string> { "1", "exit reached", "20", "40", "7" },
            page.Find(".recordings-list tbody tr").QuerySelectorAll("td").Take(5).Select(cell => cell.TextContent.Trim())
                .ToList());
    }

    [TestMethod]
    public async Task SeriesIsChosenFromTheNewestOrByItsId()
    {
        await using var context = CreateContext();
        var page = Open(context, "/recordings");
        Assert.Contains("Choose a series", page.Markup);
        Assert.IsFalse(context.Api.Calls.Any(call => call.StartsWith("series", StringComparison.Ordinal)));

        var choice = page.FindComponents<MudSelect<long?>>().Single();
        await page.InvokeAsync(() => choice.Instance.ValueChanged.InvokeAsync(16));
        page.WaitForAssertion(() => Assert.Contains("12 of 100 recorded", page.Markup));
        Assert.EndsWith("/recordings?series=16", context.Services.GetRequiredService<NavigationManager>().Uri);

        series = TestData.CreateSeries(3, SeriesStates.Completed) with { Recording = null };
        await page.Find("form input").InputAsync("3");
        page.Find("form").Submit();
        page.WaitForAssertion(() => Assert.Contains("Series 3 · Random · no recording", page.Markup));
        Assert.Contains("This series does not record.", page.Markup);
        Assert.DoesNotContain("Delete all recordings", page.Markup);
    }

    [TestMethod]
    public async Task SeriesThatIsGoneIsSaidAndNotAskedForAgain()
    {
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=5");
        page.WaitForAssertion(() => Assert.Contains("Series 5 does not exist, or no longer.", page.Markup));
        var asked = context.Api.Calls.Count(call => call == "series 5");
        await AdvanceAsync(context, page, 20);
        Assert.AreEqual(asked, context.Api.Calls.Count(call => call == "series 5"));
        Assert.IsEmpty(context.History.Entries);

        // Another one that is gone too.
        await page.InvokeAsync(() =>
            context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=6"));
        page.WaitForAssertion(() => Assert.Contains("Series 6 does not exist, or no longer.", page.Markup));
    }

    [TestMethod]
    public async Task ClickOpensTheRecordingInThePlayer()
    {
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement(".recordings-list tbody tr");

        await page.Find(".recordings-list tbody tr").ClickAsync();

        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        Assert.Contains("Episode 1 of series 16", page.Markup);
        Assert.StartsWith("Step 0 of 40", page.Find(".player-position").TextContent.Trim());
        await page.Find("button[aria-label='One step forward']").ClickAsync();
        Assert.StartsWith("Step 1 of 40 · Turn 1", page.Find(".player-position").TextContent.Trim());
    }

    [TestMethod]
    [DataRow(ErrorCodes.RecordingUnreadable, 500, "The saved recording or map cannot be read.")]
    [DataRow(ErrorCodes.RecordingNotFound, 404, "The recording does not exist, or no longer.")]
    public async Task RecordingThatCannotBeOpenedSaysWhy(string code, int status, string text)
    {
        await using var context = CreateContext();
        context.Api.Map = (_, _) => throw new ApiException(code, status);
        context.Api.Steps = (_, _, _) => throw new ApiException(code, status);
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement(".recordings-list tbody tr");

        await page.Find(".recordings-list tbody tr").ClickAsync();

        page.WaitForAssertion(() => Assert.Contains(text, page.Markup));
        Assert.IsEmpty(page.FindAll(".map"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task DeletionAsksFirst(bool isConfirmed)
    {
        await using var context = CreateContext();
        context.Api.DeleteRecordings = _ =>
        {
            recorded = 0;
            return Task.CompletedTask;
        };
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement(".recordings-list tbody tr");
        await page.Find(".recordings-list tbody tr").ClickAsync();

        GetButton(page, "Delete all recordings").Click();
        var dialog = page.WaitForElement(".mud-dialog");
        Assert.Contains("Delete 12 recordings of series 16? Results and figures stay.", dialog.TextContent);
        Assert.DoesNotContain("delete recordings 16", context.Api.Calls);
        page.FindAll(".mud-dialog button")
            .Single(button => button.TextContent.Trim() == (isConfirmed ? "Delete all recordings" : "Back")).Click();

        page.WaitForAssertion(() => Assert.IsEmpty(page.FindAll(".mud-dialog")));
        Assert.AreEqual(isConfirmed, context.Api.Calls.Contains("delete recordings 16"));
        if (isConfirmed)
        {
            page.WaitForAssertion(() => Assert.Contains("There are no recordings", page.Markup));
            Assert.Contains("The recording does not exist, or no longer.", page.Find(".recordings-player").TextContent);
        }
    }

    [TestMethod]
    [DataRow(SeriesStates.Running, 12, true)]
    [DataRow(SeriesStates.Stopped, 12, false)]
    [DataRow(SeriesStates.Completed, 0, true)]
    public async Task DeletionIsDisabledWhileTheSeriesRuns(string state, int count, bool isDisabled)
    {
        await using var context = CreateContext();
        series = series with { State = state };
        recorded = count;

        var page = Open(context, "/recordings?series=16");

        page.WaitForAssertion(() =>
            Assert.AreEqual(isDisabled, GetButton(page, "Delete all recordings").IsDisabled()));
    }

    [TestMethod]
    public async Task RecordingInTheMemoryOfHostDoesNotRemoveTheBarOfTheDatabase()
    {
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement(".recordings-list tbody tr");
        await page.Find(".recordings-list tbody tr").ClickAsync();
        context.Api.Series = (_, _) => throw TestData.NotReady();
        context.Api.SeriesList = (_, _, _) => throw TestData.NotReady();
        await AdvanceAsync(context, page, 20);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;

        await page.InvokeAsync(() => player.GoToAsync(40));
        await AdvanceAsync(context, page, 20);

        Assert.AreEqual(40, player.Shown);
        Assert.AreEqual(ServerAvailability.UnavailableText, context.History.Entries.Single().Text);
    }

    [TestMethod]
    public async Task PageThatIsGoneIsReplacedByTheLastOne()
    {
        recorded = 45;
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement(".recordings-list tbody tr");
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(3));
        page.WaitForAssertion(() => Assert.HasCount(5, page.FindAll(".recordings-list tbody tr")));

        recorded = 25;
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() =>
            Assert.AreEqual("21", page.Find(".recordings-list tbody td").TextContent.Trim()));
        Assert.HasCount(5, page.FindAll(".recordings-list tbody tr"));
        Assert.Contains("25 of 100 recorded", page.Markup);
        Assert.AreEqual("recordings 16 20 20", context.Api.Calls[^1]);
        Assert.IsEmpty(context.History.Entries);
    }

    /// <summary>Both reads of the series before are still running when another one is chosen.</summary>
    [TestMethod]
    public async Task AnswerForASeriesThatWasLeftIsDropped()
    {
        await using var context = CreateContext();
        var late = new TaskCompletionSource<SeriesDto>();
        var second = TestData.CreateSeries(17, SeriesStates.Completed) with { Brain = "Other" };
        context.Api.Series = (id, _) => id == 16 ? late.Task : Task.FromResult(second);
        var page = Open(context, "/recordings?series=16");

        await page.InvokeAsync(() =>
            context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=17"));
        await page.InvokeAsync(() => late.SetResult(series));

        page.WaitForAssertion(() => Assert.Contains("Series 17 · Other · 12 recordings", page.Markup));
        Assert.DoesNotContain("Series 16 · Random", page.Find(".recordings-list").TextContent);
        Assert.IsTrue(context.Api.Calls.Where(call => call.StartsWith("recordings", StringComparison.Ordinal))
            .All(call => call == "recordings 17 0 20" || call == "recordings 16 0 20"));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.SeriesList = (_, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([series], 1));
        context.Api.Series = (id, _) => id == series.Id ? Task.FromResult(series) : throw TestData.SeriesNotFound();
        context.Api.Recordings = (_, skip, take, _) => Task.FromResult(new RecordingListDto
        {
            Items = [.. Enumerable.Range(1, recorded).Skip(skip).Take(take).Select(CreateRecording)],
            Total = recorded,
            Maximum = 100,
            Matching = 3540,
        });
        context.Api.Steps = (from, take, _) => Task.FromResult(episode.GetSteps(from, take));
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step));
        return context;
    }

    private static RecordingSummaryDto CreateRecording(int number) => new()
    {
        Episode = number,
        Outcome = "ExitReached",
        Turns = 20,
        Steps = 40,
        BlockedSteps = 3,
        ShortestPath = 7,
        Seed = 5,
        Saved = TestData.Now,
    };

    private static IRenderedComponent<MainLayout> Open(UiTestContext context, string address)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return context.RenderPage<RecordingsPage>();
    }

    private static async Task AdvanceAsync(UiTestContext context, IRenderedComponent<MainLayout> page, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        }
    }

    private static IElement GetButton(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll(".recordings-list button").Single(button => button.TextContent.Trim() == text);
}
