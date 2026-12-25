using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>
/// Requirement 11 of spec 0009 on the two pages with a player: the tint is always that of the shown step, whatever the way to
/// it was. It is read from the drawing, together with the cell of the actor.
/// </summary>
[TestClass]
public sealed class VisionPagesTests
{
    private const int Length = 1500;

    private readonly RingEpisode episode = new(Length);

    /// <summary>Answers that wait for the test, by their call: <c>map 700</c>.</summary>
    private readonly Dictionary<string, TaskCompletionSource> held = [];

    private int played = Length;

    [TestMethod]
    public async Task TintIsThatOfTheShownStepOnEveryWay()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        AssertShows(page, 0);

        foreach (var step in new[] { 1, 0, 1, 2, 3 })
        {
            await StepAsync(page, step);
        }

        // Back over the first step that the page has: it reads those before it without their maps.
        await GoToAsync(page, 700);
        var calls = context.Api.Calls.Count;
        for (var step = 699; step >= 630; step--)
        {
            await StepAsync(page, step);
        }

        Assert.IsTrue(context.Api.Calls.Skip(calls).All(call => call.StartsWith("steps ", StringComparison.Ordinal)));
        Assert.IsGreaterThan(calls, context.Api.Calls.Count);

        foreach (var step in new[] { Length, 9, 0 })
        {
            await GoToAsync(page, step);
        }

        await StepAsync(page, 1);
        Assert.IsTrue(page.FindAll(".map-vision").Single().Matches(".map-exit ~ .map-vision"));
    }

    /// <summary>More steps than the browser keeps are played, and then it goes back to the first one.</summary>
    [TestMethod]
    public async Task TintIsRightWhenTheFirstStepsAreNoLongerKept()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        await page.InvokeAsync(() => player.StepsPerSecond = null);
        await page.InvokeAsync(player.Play);
        for (var time = 0; player.IsPlaying && time < 10 * Length; time++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromMilliseconds(1)));
        }

        AssertShows(page, Length);
        Assert.IsNull(player.Find(1));

        for (var step = Length - 1; step >= 0; step--)
        {
            await page.InvokeAsync(player.StepBackAsync);
            if (step % 10 == 0 || step is > 480 and < 520 or < 20)
            {
                AssertShows(page, step);
            }
        }
    }

    [TestMethod]
    public async Task LateAnswerOfAnOlderJumpChangesNothing()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        held["map 700"] = new TaskCompletionSource();
        held["map 903"] = new TaskCompletionSource();

        await SendGoToAsync(page, 700);
        await SendGoToAsync(page, 903);
        AssertShows(page, 0);
        await page.InvokeAsync(held["map 903"].SetResult);
        page.WaitForAssertion(() => AssertShows(page, 903));
        await page.InvokeAsync(held["map 700"].SetResult);
        AssertShows(page, 903);
        await StepAsync(page, 902);
    }

    [TestMethod]
    public async Task TintOfALiveRunThatHostHasPlayedFurtherIsThatOfTheShownStep()
    {
        await using var context = CreateContext();
        played = 130;
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => AssertShows(page, 0));
        await StepAsync(page, 1);

        played = 400;
        await StepAsync(page, 2);
        await GoToAsync(page, 125);
        played = 900;
        for (var step = 126; step <= 140; step++)
        {
            await StepAsync(page, step);
        }

        await page.Find("button[aria-label='Play']").ClickAsync();
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        for (var part = 0; part < 60; part++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromMilliseconds(50)));
            AssertShows(page, player.Shown);
        }

        Assert.IsInRange(150, 160, player.Shown);
        await page.Find("button[aria-label='Pause']").ClickAsync();
        await GoToAsync(page, 0);
        await StepAsync(page, 1);
    }

    [TestMethod]
    public async Task SwitchOfThePageOfRecordingsTakesOnlyTheTintAway()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        Assert.IsTrue(GetSwitch(page).IsChecked());
        Assert.IsFalse(GetSwitch(page).IsDisabled());
        var before = page.FindAll("svg[role=img] > *:not(.map-vision):not(.map-explored)").Select(item => item.OuterHtml).ToList();

        await GetSwitch(page).ChangeAsync(false);

        Assert.IsEmpty(page.FindAll(".map-vision"));
        Assert.AreSequenceEqual(before, page.FindAll("svg[role=img] > *:not(.map-explored)").Select(item => item.OuterHtml));
        await page.Find("button[aria-label='One step forward']").ClickAsync();
        await page.Find("button[aria-label='One step forward']").ClickAsync();
        Assert.IsEmpty(page.FindAll(".map-vision"));

        await GetSwitch(page).ChangeAsync(true);
        AssertShows(page, 2);

        // It is on again when the page is opened.
        await GetSwitch(page).ChangeAsync(false);
        page.Render(parameters => parameters.Add(layout => layout.Body, _ => { }));
        page.Render(parameters => parameters.Add(layout => layout.Body, builder =>
        {
            builder.OpenComponent<RecordingsPage>(0);
            builder.CloseComponent();
        }));
        page.WaitForAssertion(() => AssertShows(page, 0));
        Assert.IsTrue(GetSwitch(page).IsChecked());
    }

    [TestMethod]
    public async Task SwitchesOfVisionAndOfExploredCellsDoNotDependOnEachOther()
    {
        await using var context = CreateContext();
        var page = OpenRecording(context);
        await GoToAsync(page, 1);

        await GetSwitch(page).ChangeAsync(false);
        Assert.IsTrue(GetSwitch(page, "Show explored").IsChecked());
        foreach (var button in new[] { "forward", "forward", "forward", "back", "back", "back", "back" })
        {
            await page.Find($"button[aria-label='One step {button}']").ClickAsync();
            var step = page.FindComponent<EpisodePlayerView>().Instance.Player.Shown;
            Assert.IsTrue(
                episode.GetExplored(step).SetEquals(DrawnVision.Read(page.FindAll(".map-explored").Single())), $"Step {step}");
        }

        await GetSwitch(page, "Show explored").ChangeAsync(false);
        Assert.IsEmpty(page.FindAll(".map-explored"));
        await GetSwitch(page).ChangeAsync(true);
        await page.Find("button[aria-label='One step forward']").ClickAsync();
        Assert.IsEmpty(page.FindAll(".map-explored"));
        Assert.HasCount(1, page.FindAll(".map-vision"));

        await GetSwitch(page, "Show explored").ChangeAsync(true);
        AssertShows(page, 1);
    }

    [TestMethod]
    public async Task RecordingOfAnActorThatSeesTheWholeMapHasNoTintAndNoSwitch()
    {
        await using var context = CreateContext();
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step) with { Visible = null, Explored = null });
        context.Api.Steps = (from, take, _) =>
        {
            var steps = episode.GetSteps(from, take);
            return Task.FromResult(steps with { Items = [.. steps.Items.Select(step => step with { Visible = null, NewlySeen = null })] });
        };

        var page = OpenRecording(context);

        foreach (var button in new[] { "One step forward", "One step forward", "One step back" })
        {
            Assert.IsTrue(GetSwitch(page).IsDisabled());
            Assert.IsTrue(GetSwitch(page, "Show explored").IsDisabled());
            Assert.IsEmpty(page.FindAll(".map-vision, .map-explored"));
            await page.Find($"button[aria-label='{button}']").ClickAsync();
        }
    }

    private UiTestContext CreateContext()
    {
        var series = TestData.CreateSeries(16, SeriesStates.Completed);
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.CurrentLiveRun = _ => Task.FromResult<LiveRunDto?>(CreateLiveRun());
        context.Api.LiveRun = (_, _) => Task.FromResult(CreateLiveRun());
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
                    BlockedSteps = 3,
                    ShortestPath = 3,
                    Seed = 5,
                    Saved = TestData.Now,
                },
            ],
            Total = 1,
            Maximum = 100,
            Matching = 1,
        });
        context.Api.Steps = (from, take, _) => Task.FromResult(episode.GetSteps(from, take, played));
        context.Api.Map = async (step, _) =>
        {
            if (held.TryGetValue($"map {step}", out var answer))
            {
                await answer.Task;
            }

            return episode.GetMap(step);
        };
        return context;
    }

    private LiveRunDto CreateLiveRun() => new()
    {
        Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
        State = LiveRunStates.Running,
        Width = RingEpisode.Width,
        Height = RingEpisode.Height,
        BlockSharePercent = 20,
        MaxTurns = Length,
        ActorSpeed = 3,
        VisionRadius = 5,
        Brain = "Random",
        ModelId = null,
        ModelName = null,
        ModelDeleted = false,
        Seed = 77,
        Enemies = TestData.NoEnemies,
        Steps = played,
        AllSteps = played,
        Turns = null,
        Outcome = null,
        CaughtBy = null,
        Failure = null,
    };

    private static IRenderedComponent<MainLayout> OpenRecording(UiTestContext context)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=16&episode=1");
        var page = context.RenderPage<RecordingsPage>();
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        return page;
    }

    /// <summary>One step from the shown one, with its button.</summary>
    private async Task StepAsync(IRenderedComponent<MainLayout> page, int step)
    {
        var shown = page.FindComponent<EpisodePlayerView>().Instance.Player.Shown;
        Assert.AreEqual(1, Math.Abs(step - shown));
        await page.Find($"button[aria-label='One step {(step > shown ? "forward" : "back")}']").ClickAsync();
        page.WaitForAssertion(() => AssertShows(page, step));
    }

    private async Task GoToAsync(IRenderedComponent<MainLayout> page, int step)
    {
        await SendGoToAsync(page, step);
        page.WaitForAssertion(() => AssertShows(page, step));
    }

    /// <summary>Does not wait for the answer.</summary>
    private static async Task SendGoToAsync(IRenderedComponent<MainLayout> page, int step)
    {
        var id = page.FindAll("label").Single(label => label.TextContent.Trim() == "Go to step").GetAttribute("for");
        await page.Find($"#{id}").InputAsync($"{step}");
        page.FindAll("form").Single(form => form.QuerySelector($"#{id}") is not null && form.TextContent.Contains("Go", StringComparison.Ordinal)
            && form.QuerySelector("button[type=submit]") is not null).Submit();
    }

    /// <summary>The position, the actor, the tint and the grey cells are those of the step.</summary>
    private void AssertShows(IRenderedComponent<MainLayout> page, int step)
    {
        Assert.StartsWith(string.Create(CultureInfo.InvariantCulture, $"Step {step:N0} of"), page.Find(".player-position").TextContent.Trim());
        var picture = episode.GetPicture(step);
        var row = Array.FindIndex(picture, item => item.Contains('A', StringComparison.Ordinal));
        var actor = page.FindAll(".map-actor").Single();
        Assert.AreEqual(
            ($"{picture[row].IndexOf('A', StringComparison.Ordinal)}.5", $"{row}.5"),
            (actor.GetAttribute("cx"), actor.GetAttribute("cy")));
        var visible = DrawnVision.FromPicture(picture, hidden: "?");
        Assert.IsTrue(
            visible.SetEquals(DrawnVision.Read(page.FindAll(".map-vision").Single())),
            $"Step {step}: {page.Find(".map-vision").GetAttribute("d")}");
        Assert.IsTrue(
            DrawnVision.Read(page.FindAll(".map-explored").Single()).SetEquals(episode.GetExplored(step).Except(visible)),
            $"Step {step}: {page.Find(".map-explored").GetAttribute("d")}");
    }

    private static IElement GetSwitch(IRenderedComponent<MainLayout> page, string name = "Show vision") =>
        page.FindAll("label").Single(label => label.TextContent.Trim() == name).QuerySelector("input")!;
}
