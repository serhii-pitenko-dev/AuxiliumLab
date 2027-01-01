using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>
/// AC-8 of spec 0010 in an episode of 3,000 steps, three times as many as the browser keeps. The grey cells are read from the
/// drawing. See <see cref="VisionPagesTests"/> for the short ways and for a live run.
/// </summary>
[TestClass]
public sealed class ExploredPagesTests
{
    private const int Length = 3000;

    private readonly LongWayEpisode episode = new(Length);

    /// <summary>Answers that wait for the test, by the step of their map.</summary>
    private readonly Dictionary<int, TaskCompletionSource> held = [];

    /// <summary>Why no maps and no steps are given now.</summary>
    private ApiException? refusal;

    /// <summary>
    /// Without a page, because drawing every step takes long: all steps are played, so the first ones are dropped, and then it
    /// goes back to the start.
    /// </summary>
    [TestMethod]
    public async Task ExploredCellsAreRightWhenTheFirstStepsAreNoLongerKept()
    {
        var clock = new FakeTimeProvider(TestData.Now);
        var source = new Source(episode);
        using var player = new EpisodePlayer(
            source, new EpisodeProgress(Length, new EpisodeEnd(Length / 3)), clock, fault => throw fault);
        await player.OpenAsync();
        player.StepsPerSecond = null;
        player.Play();
        for (var time = 0; player.IsPlaying && time < 10 * Length; time++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(1));
        }

        AssertExplored(Length);
        Assert.IsNull(player.Find(1500));
        for (var step = Length - 1; step >= 0; step--)
        {
            await player.StepBackAsync();
            AssertExplored(step);
        }

        for (var step = 1; step <= 50; step++)
        {
            await player.StepForwardAsync();
            AssertExplored(step);
        }

        // Only the initial state: going back needs no other map.
        Assert.AreSequenceEqual([0], source.Maps);

        void AssertExplored(int step)
        {
            Assert.AreEqual(step, player.Shown);
            var cells = player.Map!.Explored!.GetRuns()
                .SelectMany(run => Enumerable.Range(run.From, run.To - run.From + 1).Select(x => new PositionDto(x, run.Y)));
            Assert.IsTrue(episode.GetExplored(step).SetEquals(cells), $"Step {step}");
        }
    }

    [TestMethod]
    public async Task GreyCellsAreRightOnEveryWayThroughALongEpisode()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;

        await GoToAsync(page, player, Length);
        var maps = CountMaps(context);
        for (var step = Length - 1; step >= 2850; step--)
        {
            await page.InvokeAsync(player.StepBackAsync);
            AssertShows(page, step);
        }

        // It has read only steps for that.
        Assert.AreEqual(maps, CountMaps(context));

        await GoToAsync(page, player, 0);
        for (var step = 1; step <= 30; step++)
        {
            await page.InvokeAsync(player.StepForwardAsync);
            AssertShows(page, step);
        }

        foreach (var step in new[] { 2222, 40, 2999, 1000, 0, Length })
        {
            await GoToAsync(page, player, step);
        }
    }

    /// <summary>The switches after the same ways: without vision everything explored is grey, without explored nothing.</summary>
    [TestMethod]
    public async Task SwitchesCountAtEveryPlaceOfALongEpisode()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;

        await SwitchAsync(page, "Show vision", isOn: false);
        foreach (var step in new[] { 0, 1, 2, 1, 0, 1700, 1701, 1700, 1699, 5 })
        {
            await page.InvokeAsync(() => player.GoToAsync(step));
            AssertGrey(page, episode.GetExplored(step), $"Step {step}");
            Assert.IsEmpty(page.FindAll(".map-vision"));
        }

        await SwitchAsync(page, "Show explored", isOn: false);
        await page.InvokeAsync(() => player.GoToAsync(1800));
        Assert.IsEmpty(page.FindAll(".map-explored"));
        await SwitchAsync(page, "Show vision", isOn: true);
        await page.InvokeAsync(player.StepBackAsync);
        Assert.IsEmpty(page.FindAll(".map-explored"));

        await SwitchAsync(page, "Show explored", isOn: true);
        AssertShows(page, 1799);
    }

    [TestMethod]
    public async Task RefusedJumpThatIsRepeatedShowsTheCellsOfItsStep()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        await GoToAsync(page, player, 60);

        refusal = new ApiException("Unexpected", 500);
        await page.InvokeAsync(() => player.GoToAsync(2500));
        Assert.IsNotNull(player.Failure);
        AssertShows(page, 60);
        await page.InvokeAsync(player.StepBackAsync);
        AssertShows(page, 59);

        refusal = null;
        await GoToAsync(page, player, 2500);
        await page.InvokeAsync(player.StepBackAsync);
        AssertShows(page, 2499);
    }

    /// <summary>The steps before the kept ones cannot be read at first. The user goes on to press the button.</summary>
    [TestMethod]
    public async Task RefusedReadOnTheWayBackThatIsRepeatedShowsTheCellsOfEveryStep()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        await GoToAsync(page, player, 2000);
        refusal = new ApiException("Unexpected", 500);
        var pressed = 0;
        for (; pressed < 60; pressed++)
        {
            await page.InvokeAsync(player.StepBackAsync);
            AssertShows(page, player.Shown);
        }

        Assert.IsNotNull(player.Failure);
        Assert.IsGreaterThan(2000 - pressed, player.Shown);

        refusal = null;
        for (var step = player.Shown - 1; step >= 1900; step--)
        {
            await page.InvokeAsync(player.StepBackAsync);
            AssertShows(page, step);
        }
    }

    /// <summary>Host does not answer for a moment; the page repeats the read by itself.</summary>
    [TestMethod]
    public async Task JumpThatGetsItsAnswerLaterShowsTheCellsOfItsStep()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        refusal = new ApiException(ApiException.NoAnswer);
        await page.InvokeAsync(() => { _ = player.GoToAsync(1234); });
        AssertShows(page, 0);

        refusal = null;
        await context.AdvanceAsync(page, 5);

        page.WaitForAssertion(() => AssertShows(page, 1234));
    }

    [TestMethod]
    public async Task OvertakenJumpChangesNothing()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        held[2800] = new TaskCompletionSource();
        held[700] = new TaskCompletionSource();
        await page.InvokeAsync(() => { _ = player.GoToAsync(2800); });
        await page.InvokeAsync(() => { _ = player.GoToAsync(700); });

        await page.InvokeAsync(held[700].SetResult);
        page.WaitForAssertion(() => AssertShows(page, 700));
        await page.InvokeAsync(held[2800].SetResult);
        AssertShows(page, 700);

        await page.InvokeAsync(player.StepBackAsync);
        AssertShows(page, 699);
        await page.InvokeAsync(player.StepForwardAsync);
        await page.InvokeAsync(player.StepForwardAsync);
        AssertShows(page, 701);
    }

    /// <summary>The block and the exit were seen long ago, so both are in grey cells.</summary>
    [TestMethod]
    public async Task BlockAndExitInGreyCellsAreDrawnAsBefore()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        await GoToAsync(page, player, 300);
        var grey = ReadGrey(page);
        Assert.Contains(ToDrawing(LongWayEpisode.Block), grey);
        Assert.Contains(ToDrawing(LongWayEpisode.Exit), grey);
        var withGrey = GetOthers();
        Assert.IsTrue(page.FindAll(".map-explored ~ .map-block").Count == 1 && page.FindAll(".map-explored ~ .map-exit").Count == 1);

        await SwitchAsync(page, "Show explored", isOn: false);

        Assert.AreSequenceEqual(GetOthers(), withGrey);

        List<string> GetOthers() =>
            [.. page.FindAll("svg[role=img] > *:not(.map-explored)").Select(item => item.OuterHtml)];
    }

    private UiTestContext CreateContext()
    {
        var series = TestData.CreateSeries(16, SeriesStates.Completed);
        var context = new UiTestContext();
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([series], 1));
        context.Api.Series = (_, _) => Task.FromResult(series);
        context.Api.Recordings = (_, _, _, _) => Task.FromResult(new RecordingListDto
        {
            Items =
            [
                new RecordingSummaryDto
                {
                    Episode = 1,
                    Outcome = "TurnLimitReached",
                    CaughtBy = null,
                    Turns = Length / 3,
                    Steps = Length,
                    AllSteps = Length,
                    BlockedSteps = Length / 10,
                    ShortestPath = 21,
                    Seed = 5,
                    Saved = TestData.Now,
                },
            ],
            Total = 1,
            Maximum = 100,
            Matching = 1,
        });
        context.Api.Steps = (from, take, _) =>
            refusal is null ? Task.FromResult(episode.GetSteps(from, take)) : throw refusal;
        context.Api.Map = async (step, _) =>
        {
            if (held.TryGetValue(step, out var answer))
            {
                await answer.Task;
            }

            return refusal is null ? episode.GetMap(step) : throw refusal;
        };
        return context;
    }

    private static IRenderedComponent<MainLayout> OpenRecording(UiTestContext context)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=16&episode=1");
        var page = context.RenderPage<RecordingsPage>();
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        return page;
    }

    private async Task GoToAsync(IRenderedComponent<MainLayout> page, EpisodePlayer player, int step)
    {
        await page.InvokeAsync(() => player.GoToAsync(step));
        page.WaitForAssertion(() => AssertShows(page, step));
    }

    private static Task SwitchAsync(IRenderedComponent<MainLayout> page, string name, bool isOn) =>
        page.FindAll("label").Single(label => label.TextContent.Trim() == name).QuerySelector("input")!.ChangeAsync(isOn);

    private static int CountMaps(UiTestContext context) =>
        context.Api.Calls.Count(call => call.StartsWith("map ", StringComparison.Ordinal));

    private void AssertShows(IRenderedComponent<MainLayout> page, int step)
    {
        Assert.StartsWith(string.Create(CultureInfo.InvariantCulture, $"Step {step:N0} of"), page.Find(".player-position").TextContent.Trim());
        var visible = episode.GetVisible(step);
        Assert.IsTrue(
            DrawnVision.Read(page.FindAll(".map-vision").Single()).SetEquals(visible.Select(ToDrawing)), $"Vision of step {step}");
        AssertGrey(page, episode.GetExplored(step).Except(visible), $"Step {step}");
    }

    private static void AssertGrey(IRenderedComponent<MainLayout> page, IEnumerable<PositionDto> expected, string message)
    {
        var (grey, cells) = (ReadGrey(page), expected.Select(ToDrawing).ToHashSet());
        Assert.IsTrue(
            grey.SetEquals(cells),
            $"{message}: too many {string.Join(' ', grey.Except(cells))}, missing {string.Join(' ', cells.Except(grey))}");
    }

    private static HashSet<(int Row, int Column)> ReadGrey(IRenderedComponent<MainLayout> page) =>
        DrawnVision.Read(page.FindAll(".map-explored").Single());

    private static (int Row, int Column) ToDrawing(PositionDto cell) => (LongWayEpisode.Height - 1 - cell.Y, cell.X);

    /// <summary>Answers at once.</summary>
    private sealed class Source(LongWayEpisode episode) : IEpisodeSource
    {
        public List<int> Maps { get; } = [];

        public Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken) =>
            Task.FromResult(episode.GetSteps(from, take));

        public Task<PagedListDto<ViewedStepDto>> ReadActorStepsAsync(
            int actor, int before, int take, CancellationToken cancellationToken) =>
            throw new NotSupportedException("The episode has no enemies.");

        public Task<PagedListDto<ViewedStepDto>> ReadNextStepAsync(int actor, int from, CancellationToken cancellationToken) =>
            throw new NotSupportedException("The episode has no trained model.");

        public Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken)
        {
            Maps.Add(step);
            return Task.FromResult(episode.GetMap(step));
        }

        public Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException("The episode has ended.");
    }
}
