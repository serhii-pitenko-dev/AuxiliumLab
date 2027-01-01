using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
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

    /// <summary>The recorded episodes, 1 to <see cref="recorded"/> by default.</summary>
    private IReadOnlyList<int>? numbers;

    [TestMethod]
    public async Task ChosenSeriesOfTheAddressShowsItsRecordings()
    {
        await using var context = CreateContext();

        var page = Open(context, "/recordings?series=16");

        page.WaitForAssertion(() => Assert.Contains("12 of 100 recorded, 3,540 matching", page.Markup));
        Assert.Contains("Series 16 · Random · 12 recordings", page.Markup);
        Assert.HasCount(12, page.FindAll("tbody tr"));
        CollectionAssert.AreEqual(
            new List<string> { "1", "exit reached", "20", "40", "7" },
            page.Find("tbody tr").QuerySelectorAll("td").Skip(1).Take(5).Select(cell => cell.TextContent.Trim())
                .ToList());
    }

    /// <summary>Spec 0013, requirement 11.</summary>
    [TestMethod]
    public async Task RecordingsOfADeletedModelHaveItsLastName()
    {
        await using var context = CreateContext();
        series = series with { Brain = "TrainedModel", ModelId = 3, ModelName = "Mine", ModelDeleted = true };

        var page = Open(context, "/recordings?series=16");

        page.WaitForAssertion(() => Assert.Contains("Series 16 · Mine (deleted) · 12 recordings", page.Markup));
        Assert.HasCount(12, page.FindAll("tbody tr"));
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
        page.WaitForElement("tbody tr");

        await page.Find("tbody tr").ClickAsync();

        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        Assert.Contains("Series 16 · Episode 1 · exit reached · 20 turns, 40 steps", page.Markup);
        Assert.IsEmpty(page.FindAll("tbody tr"));
        Assert.IsEmpty(page.FindComponents<MudSelect<long?>>());
        Assert.EndsWith("/recordings?series=16&episode=1", GetAddress(context));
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
        page.WaitForElement("tbody tr");

        await page.Find("tbody tr").ClickAsync();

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
        page.WaitForElement("tbody tr");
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
        }
    }

    [TestMethod]
    public async Task NeighboursAreOpenedInTheOrderOfTheList()
    {
        await using var context = CreateContext();
        numbers = [2, 5, 9];
        var page = Open(context, "/recordings?series=16&episode=5");
        await WaitForEpisodeAsync(page, 5);

        GetButton(page, "Next").Click();
        await WaitForEpisodeAsync(page, 9);
        Assert.IsTrue(GetButton(page, "Next").IsDisabled());
        Assert.IsFalse(GetButton(page, "Previous").IsDisabled());

        GetButton(page, "Previous").Click();
        await WaitForEpisodeAsync(page, 5);
        GetButton(page, "Previous").Click();
        await WaitForEpisodeAsync(page, 2);
        Assert.IsTrue(GetButton(page, "Previous").IsDisabled());
        Assert.IsFalse(GetButton(page, "Next").IsDisabled());
    }

    [TestMethod]
    public async Task NeighboursAreOpenedOverThePagesAndTheListStaysAtTheLastOne()
    {
        recorded = 45;
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement("tbody tr");
        await page.FindAll("tbody tr")[19].ClickAsync();
        await WaitForEpisodeAsync(page, 20);

        GetButton(page, "Next").Click();
        await WaitForEpisodeAsync(page, 21);
        GetButton(page, "Previous").Click();
        await WaitForEpisodeAsync(page, 20);
        GetButton(page, "Next").Click();
        await WaitForEpisodeAsync(page, 21);
        Assert.IsFalse(GetButton(page, "Previous").IsDisabled());
        Assert.IsFalse(GetButton(page, "Next").IsDisabled());

        await BackToRecordingsAsync(context, page);
        page.WaitForAssertion(() => Assert.HasCount(20, page.FindAll("tbody tr")));
        Assert.AreEqual("21", page.Find("tbody td:nth-child(2)").TextContent.Trim());
    }

    /// <summary>So that Back of the browser goes from the player to the list, however many recordings were looked at.</summary>
    [TestMethod]
    public async Task OnlyAClickInTheListMakesAnEntryInTheHistory()
    {
        recorded = 21;
        await using var context = CreateContext();
        var navigation = context.Services.GetRequiredService<BunitNavigationManager>();
        var page = Open(context, "/recordings?series=16");
        page.WaitForElement("tbody tr");
        await page.FindAll("tbody tr")[18].ClickAsync();
        await WaitForEpisodeAsync(page, 19);
        Assert.IsFalse(navigation.History.First().Options.ReplaceHistoryEntry);

        foreach (var number in new[] { 20, 21 })
        {
            GetButton(page, "Next").Click();
            await WaitForEpisodeAsync(page, number);
            Assert.EndsWith($"/recordings?series=16&episode={number}", navigation.Uri);
            Assert.IsTrue(navigation.History.First().Options.ReplaceHistoryEntry);
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(203)]
    [DataRow(500)]
    [DataRow(999)]
    public async Task AddressWithAnEpisodeOpensItAndItsPageOfTheList(int number)
    {
        recorded = 1000;
        await using var context = CreateContext();

        var page = Open(context, $"/recordings?series=16&episode={number}");

        await WaitForEpisodeAsync(page, number);
        Assert.IsLessThanOrEqualTo(7, context.Api.Calls.Count(call => call.StartsWith("recordings", StringComparison.Ordinal)));
        // The choice of the series is not shown, so it is not read.
        Assert.DoesNotContain("list 0 20", context.Api.Calls);
        await BackToRecordingsAsync(context, page);
        page.WaitForAssertion(() => Assert.Contains(
            $"{number}", page.FindAll("tbody tr").Select(row => row.QuerySelector("td:nth-child(2)")!.TextContent.Trim())));
        page.WaitForAssertion(() => Assert.Contains("list 0 20", context.Api.Calls));
    }

    [TestMethod]
    [DataRow(7)]
    [DataRow(0)]
    [DataRow(5000)]
    public async Task AddressWithAnEpisodeWithoutARecordingSaysSo(int number)
    {
        await using var context = CreateContext();
        numbers = [2, 5, 9];

        var page = Open(context, $"/recordings?series=16&episode={number}");

        page.WaitForAssertion(() =>
            Assert.Contains($"Episode {number} of series 16 has no recording, or no longer.", page.Markup));
        Assert.IsEmpty(page.FindComponents<EpisodePlayerView>());
        await BackToRecordingsAsync(context, page);
        page.WaitForAssertion(() => Assert.HasCount(3, page.FindAll("tbody tr")));
        Assert.IsEmpty(context.History.Entries);
    }

    /// <summary>In another tab. The player has all steps and would not notice it by itself.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task RecordingThatIsDeletedWhileItIsShownIsSaid(bool withItsSeries)
    {
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=5");
        await WaitForEpisodeAsync(page, 5);

        recorded = 0;
        if (withItsSeries)
        {
            context.Api.Series = (_, _) => throw TestData.SeriesNotFound();
        }

        await AdvanceAsync(context, page, 5);

        var text = withItsSeries ? "The series does not exist, or no longer." : "The recording does not exist, or no longer.";
        page.WaitForAssertion(() => Assert.Contains(text, page.Markup));
        Assert.HasCount(1, page.FindAll(".map-actor"));
        Assert.IsTrue(GetButton(page, "Next").IsDisabled());
        Assert.IsTrue(GetButton(page, "Previous").IsDisabled());
        await BackToRecordingsAsync(context, page);
        page.WaitForAssertion(() => Assert.Contains(
            withItsSeries ? "Series 16 does not exist, or no longer." : "There are no recordings", page.Markup));
    }

    /// <summary>New recordings of a running series come between the others.</summary>
    [TestMethod]
    public async Task RecordingThatMovesToAnotherPageStaysOpen()
    {
        series = series with { State = SeriesStates.Running };
        numbers = [.. Enumerable.Range(1, 21).Select(number => number * 100)];
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=2000");
        await WaitForEpisodeAsync(page, 2000);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;

        numbers = [.. Enumerable.Range(1, 60), .. numbers];
        await AdvanceAsync(context, page, 5);

        Assert.AreSame(player, page.FindComponent<EpisodePlayerView>().Instance.Player);
        Assert.IsNull(player.Failure);
        GetButton(page, "Next").Click();
        await WaitForEpisodeAsync(page, 2100);
        await BackToRecordingsAsync(context, page);
        page.WaitForAssertion(() => Assert.AreEqual("2100", page.Find("tbody td:nth-child(2)").TextContent.Trim()));
    }

    /// <summary>It is then on the page of the opened one, and no longer on the page before.</summary>
    [TestMethod]
    public async Task PreviousOneIsFoundWhenARecordingWasSavedSinceTheLastPoll()
    {
        series = series with { State = SeriesStates.Running };
        numbers = [.. Enumerable.Range(59, 40)];
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=79");
        await WaitForEpisodeAsync(page, 79);

        numbers = [58, .. numbers];
        GetButton(page, "Previous").Click();

        await WaitForEpisodeAsync(page, 78);
    }

    [TestMethod]
    public async Task PreviousOneIsFoundWhenARecordingIsSavedDuringTheSearch()
    {
        series = series with { State = SeriesStates.Running };
        numbers = [.. Enumerable.Range(59, 40)];
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=79");
        await WaitForEpisodeAsync(page, 79);
        var answer = context.Api.Recordings!;
        context.Api.Recordings = (id, skip, take, cancellationToken) =>
        {
            if (skip == 0 && numbers is { Count: 40 })
            {
                numbers = [58, .. numbers];
            }

            return answer(id, skip, take, cancellationToken);
        };

        GetButton(page, "Previous").Click();

        await WaitForEpisodeAsync(page, 78);
    }

    /// <summary>All were deleted in another tab, and the resumed series has recorded other episodes since then.</summary>
    [TestMethod]
    public async Task PreviousOneIsFoundWhenTheOpenedOneIsNoLongerInTheList()
    {
        series = series with { State = SeriesStates.Running };
        numbers = [.. Enumerable.Range(59, 40)];
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=79");
        await WaitForEpisodeAsync(page, 79);

        numbers = [.. Enumerable.Range(1, 30), .. Enumerable.Range(120, 30)];
        GetButton(page, "Previous").Click();

        await WaitForEpisodeAsync(page, 30);
    }

    [TestMethod]
    public async Task NeighbourOnAnotherPageComesWhenTheDatabaseIsBack()
    {
        recorded = 21;
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=20");
        await WaitForEpisodeAsync(page, 20);
        var available = context.Api.Recordings;
        context.Api.Recordings = (_, _, _, _) => throw TestData.NotReady();

        GetButton(page, "Next").Click();
        await AdvanceAsync(context, page, 20);
        Assert.Contains("Episode 20 ·", page.Markup);
        Assert.IsTrue(GetButton(page, "Next").IsDisabled());

        context.Api.Recordings = available;
        await AdvanceAsync(context, page, 5);
        await WaitForEpisodeAsync(page, 21);
    }

    [TestMethod]
    public async Task SpeedAndPauseAreKeptForTheNextRecording()
    {
        await using var context = CreateContext();
        var page = Open(context, "/recordings?series=16&episode=1");
        await WaitForEpisodeAsync(page, 1);
        await GetInput(page, "Steps per second").InputAsync("20");
        await GetInput(page, "Pause between turns, s").InputAsync("1.5");

        GetButton(page, "Next").Click();
        await WaitForEpisodeAsync(page, 2);
        AssertPace();
        await BackToRecordingsAsync(context, page);
        page.WaitForElement("tbody tr");
        await page.Find("tbody tr").ClickAsync();
        await WaitForEpisodeAsync(page, 1);
        AssertPace();

        void AssertPace()
        {
            var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
            Assert.AreEqual(20, player.StepsPerSecond);
            Assert.AreEqual(TimeSpan.FromSeconds(1.5), player.PauseBetweenTurns);
            Assert.AreEqual("1.5", GetInput(page, "Pause between turns, s").GetAttribute("value"));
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
        page.WaitForElement("tbody tr");
        await page.Find("tbody tr").ClickAsync();
        context.Api.Series = (_, _) => throw TestData.NotReady();
        context.Api.SeriesList = (_, _, _, _) => throw TestData.NotReady();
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
        page.WaitForElement("tbody tr");
        await page.InvokeAsync(() => page.FindComponent<MudPagination>().Instance.SelectedChanged.InvokeAsync(3));
        page.WaitForAssertion(() => Assert.HasCount(5, page.FindAll("tbody tr")));

        recorded = 25;
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() =>
            Assert.AreEqual("21", page.Find("tbody td:nth-child(2)").TextContent.Trim()));
        Assert.HasCount(5, page.FindAll("tbody tr"));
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
        Assert.DoesNotContain("Series 16 · Random", page.Markup);
        Assert.IsTrue(context.Api.Calls.Where(call => call.StartsWith("recordings", StringComparison.Ordinal))
            .All(call => call == "recordings 17 0 20" || call == "recordings 16 0 20"));
    }

    /// <summary>The page goes on reading: the series can be chosen again.</summary>
    [TestMethod]
    public async Task AnswerAfterTheSeriesWasLeftForTheEmptyPageIsDropped()
    {
        await using var context = CreateContext();
        var late = new TaskCompletionSource<SeriesDto>();
        context.Api.Series = (_, _) => late.Task;
        var page = Open(context, "/recordings?series=16");
        var navigation = context.Services.GetRequiredService<NavigationManager>();

        await page.InvokeAsync(() => navigation.NavigateTo("/recordings"));
        await page.InvokeAsync(() => late.SetResult(series));

        page.WaitForAssertion(() => Assert.Contains("Choose a series to see its recordings.", page.Markup));
        Assert.DoesNotContain("12 of 100 recorded", page.Markup);
        await page.InvokeAsync(() => navigation.NavigateTo("/recordings?series=16"));
        page.WaitForAssertion(() => Assert.Contains("12 of 100 recorded", page.Markup));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([series], 1));
        context.Api.Series = (id, _) => id == series.Id ? Task.FromResult(series) : throw TestData.SeriesNotFound();
        context.Api.Recordings = (_, skip, take, _) =>
        {
            var all = numbers ?? [.. Enumerable.Range(1, recorded)];
            return Task.FromResult(new RecordingListDto
            {
                Items = [.. all.Skip(skip).Take(take).Select(CreateRecording)],
                Total = all.Count,
                Maximum = 100,
                Matching = 3540,
            });
        };
        context.Api.Steps = (from, take, _) => Task.FromResult(episode.GetSteps(from, take));
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step));
        return context;
    }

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

    private static IRenderedComponent<MainLayout> Open(UiTestContext context, string address)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return context.RenderPage<RecordingsPage>();
    }

    /// <summary>The player shows this recording, with its map.</summary>
    private static async Task WaitForEpisodeAsync(IRenderedComponent<MainLayout> page, int number)
    {
        page.WaitForAssertion(() => Assert.Contains($"Series 16 · Episode {number} ·", page.Markup));
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        await page.InvokeAsync(() => { });
    }

    /// <summary>The link is followed by the browser, not by bUnit.</summary>
    private static Task BackToRecordingsAsync(UiTestContext context, IRenderedComponent<MainLayout> page)
    {
        var link = page.FindAll("a").Single(item => item.TextContent.Trim() == "Back to recordings").GetAttribute("href")!;
        return page.InvokeAsync(() => context.Services.GetRequiredService<NavigationManager>().NavigateTo(link));
    }

    private static string GetAddress(UiTestContext context) =>
        context.Services.GetRequiredService<NavigationManager>().Uri;

    private static IElement GetInput(IRenderedComponent<MainLayout> page, string label) =>
        page.Find($"#{page.FindAll("label").First(item => item.TextContent.Trim() == label).GetAttribute("for")}");

    private static async Task AdvanceAsync(UiTestContext context, IRenderedComponent<MainLayout> page, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        }
    }

    private static IElement GetButton(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll("button").Single(button => button.TextContent.Trim() == text);
}
