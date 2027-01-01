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
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>Spec 0014, requirements 25 and 26, on the page of a recording: everything is that of the shown step.</summary>
[TestClass]
public sealed class EnemyPagesTests
{
    private const int Length = 900;
    private const string EnemyVision = "Show enemy vision";

    private readonly TestEpisode episode = new(Length, enemies: 3);
    private bool seesWholeMap;

    [TestMethod]
    public async Task AreasActorsAndTrailAreThoseOfTheShownStepOnEveryWay()
    {
        await using var context = CreateContext(episode);
        var page = Open(context);
        AssertShows(page, 0);

        foreach (var step in Enumerable.Range(1, 40).Concat(Enumerable.Range(20, 20).Reverse()))
        {
            await StepToAsync(page, step);
        }

        // The numbers are in the middle of turns, of the hero and of enemies.
        foreach (var step in new[] { 700, 341, 342, 343, 344, 345, 346, 3, Length, 0 })
        {
            await GoToAsync(page, step);
            if (step > 0)
            {
                await StepToAsync(page, step - 1);
            }
        }
    }

    [TestMethod]
    public async Task EachSwitchTakesOnlyItsOwnAreaAway()
    {
        await using var context = CreateContext(episode);
        var page = Open(context);
        await GoToAsync(page, 5);

        await GetSwitch(page, EnemyVision).ChangeAsync(false);
        Assert.IsEmpty(page.FindAll(".map-enemy-vision"));
        Assert.HasCount(1, page.FindAll(".map-vision"));
        Assert.HasCount(3, page.FindAll(".map-enemy"));
        Assert.Contains("Seen by an enemy: no", page.Find(".player-seen").TextContent);
        // One line: the position, whether the hero is seen, and the switch. The buttons have the other two.
        var line = page.Find(".player-seen").ParentElement!;
        Assert.MatchesRegex(@"^\S.*\s+Seen by an enemy: no\s*Show enemy vision\s*$", line.TextContent.Trim());

        await GetSwitch(page, "Show vision").ChangeAsync(false);
        await GetSwitch(page, EnemyVision).ChangeAsync(true);
        Assert.HasCount(1, page.FindAll(".map-enemy-vision"));
        Assert.IsEmpty(page.FindAll(".map-vision"));

        await GetSwitch(page, "Show vision").ChangeAsync(true);
        AssertShows(page, 5);
    }

    [TestMethod]
    public async Task EnemiesThatSeeTheWholeMapHaveNoTintAndNoSwitchButTheWordIsThere()
    {
        await using var context = CreateContext(episode);
        seesWholeMap = true;
        var page = Open(context);

        await page.Find("button[aria-label='One step forward']").ClickAsync();

        Assert.IsEmpty(page.FindAll(".map-enemy-vision"));
        Assert.IsTrue(GetSwitch(page, EnemyVision).IsDisabled());
        Assert.IsFalse(GetSwitch(page, "Show vision").IsDisabled());
        Assert.HasCount(1, page.FindAll(".map-vision"));
        Assert.Contains("Seen by an enemy: yes", page.Find(".player-seen").TextContent);
    }

    [TestMethod]
    public async Task WithoutEnemiesNothingOfThemIsOnThePage()
    {
        var alone = new TestEpisode(40);
        await using var context = CreateContext(alone);
        var page = Open(context);
        await page.Find("button[aria-label='One step forward']").ClickAsync();

        Assert.IsEmpty(page.FindAll(".map-enemy, .map-enemy-vision, .map-trail-casing, .player-seen"));
        Assert.DoesNotContain("enemy", page.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.IsEmpty(page.FindComponents<MudSelect<ActorChoice>>());
        Assert.StartsWith("Step 1 of 40 · Turn 1", page.Find(".player-position").TextContent.Trim());
    }

    [TestMethod]
    public async Task JournalNamesTheActorsAndHasThoseOfTheChosenOne()
    {
        await using var context = CreateContext(episode);
        var page = Open(context);
        var step = episode.Steps.Last(item => item.Actor != 1).Number;
        Assert.AreSequenceEqual(["Hero", "Enemy 1", "Enemy 2", "Enemy 3", "All"], page.ChooseActor("All"));
        await GoToAsync(page, step);
        page.WaitForAssertion(() => Assert.StartsWith(
            $"Step {step} · Turn ", page.Find("button.journal-line").TextContent.Trim()));
        Assert.Contains($"· Enemy {episode.Steps[step - 1].Actor - 4}: ", page.Find("button.journal-line").TextContent);

        page.ChooseActor("Hero");

        // The shown step is not in the list.
        var newest = episode.Steps.Take(step).Last(item => item.Actor == 1).Number;
        page.WaitForAssertion(() => Assert.StartsWith(
            $"Step {newest} · Turn ", page.Find("button.journal-line").TextContent.Trim()));
        Assert.IsTrue(page.FindAll("button.journal-line")
            .All(line => line.TextContent.Contains("· Hero: ", StringComparison.Ordinal)));

        await page.Find("button.journal-line").ClickAsync();
        page.WaitForAssertion(() => AssertShows(page, newest));

        page.ChooseActor("All");
        page.WaitForAssertion(() => Assert.IsTrue(page.FindAll("button.journal-line")
            .Any(line => line.TextContent.Contains("· Enemy ", StringComparison.Ordinal))));
    }

    [TestMethod]
    public async Task EndNamesTheEnemyAndBothNumbersOfSteps()
    {
        await using var context = CreateContext(episode);
        var page = Open(context);
        Assert.Contains("Episode 1 · caught by enemy 2 · 5 turns, 300 steps of the hero, 900 of all actors", page.Markup);

        await GoToAsync(page, Length);

        page.WaitForAssertion(() => Assert.AreEqual(
            "Caught by enemy 2 after 5 turns, 300 steps of the hero, 900 of all actors",
            page.Find(".journal-end").TextContent.Trim()));
    }

    private UiTestContext CreateContext(TestEpisode shown)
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
                    Outcome = shown == episode ? "Caught" : "ExitReached",
                    CaughtBy = shown == episode ? 2 : null,
                    Turns = 5,
                    Steps = shown == episode ? 300 : shown.Steps.Count,
                    AllSteps = shown.Steps.Count,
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
        context.Api.Steps = (from, take, _) =>
        {
            var steps = shown.GetSteps(from, take);
            return Task.FromResult(steps with
            {
                Items = [.. steps.Items.Select(step => step with { EnemyView = Change(step.EnemyView) })],
            });
        };
        context.Api.ActorSteps = (range, _) => Task.FromResult(shown.GetActorSteps(range));
        context.Api.Map = (step, _) =>
        {
            var map = shown.GetMap(step);
            return Task.FromResult(map with { EnemyView = Change(map.EnemyView) });
        };
        return context;

        EnemyViewDto? Change(EnemyViewDto? view) =>
            seesWholeMap ? new EnemyViewDto([], SeesWholeMap: true, SeesHero: true) : view;
    }

    private static IRenderedComponent<MainLayout> Open(UiTestContext context)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=16&episode=1");
        var page = context.RenderPage<RecordingsPage>();
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        return page;
    }

    /// <summary>With the button, to a neighbour of the shown step.</summary>
    private async Task StepToAsync(IRenderedComponent<MainLayout> page, int step)
    {
        var shown = page.FindComponent<EpisodePlayerView>().Instance.Player.Shown;
        Assert.AreEqual(1, Math.Abs(step - shown));
        await page.Find($"button[aria-label='One step {(step > shown ? "forward" : "back")}']").ClickAsync();
        page.WaitForAssertion(() => AssertShows(page, step));
    }

    private async Task GoToAsync(IRenderedComponent<MainLayout> page, int step)
    {
        await page.InvokeAsync(() => page.FindComponent<EpisodePlayerView>().Instance.Player.GoToAsync(step));
        page.WaitForAssertion(() => AssertShows(page, step));
    }

    private void AssertShows(IRenderedComponent<MainLayout> page, int step)
    {
        var position = page.Find(".player-position").TextContent.Trim();
        Assert.StartsWith($"Step {step} of 900 (all actors)", position);
        AssertIsAt(page.FindAll(".map-actor").Single(), "cx", "cy", episode.GetCellAfter(step), offset: 0.5);
        var enemies = page.FindAll(".map-enemy");
        Assert.HasCount(3, enemies);
        for (var number = 1; number <= 3; number++)
        {
            // The square is as wide as the circle of the hero, 0.72.
            AssertIsAt(enemies[number - 1], "x", "y", episode.GetEnemyAfter(number, step), offset: 0.14);
        }

        Assert.AreSequenceEqual(["1", "2", "3"], page.FindAll(".map-enemy-number").Select(text => text.TextContent));
        AssertTint(page, ".map-enemy-vision", episode.GetEnemyView(step)!.Cells);
        AssertTint(page, ".map-vision", TestEpisode.GetVisible(step));
        Assert.AreEqual(
            $"Seen by an enemy: {(step % 3 == 0 ? "yes" : "no")}", page.Find(".player-seen").TextContent.Trim());
        if (step == 0)
        {
            Assert.IsEmpty(page.FindAll(".map-trail, .map-bump, .map-stay"));
            return;
        }

        // The trail is as long as the moves of this actor in this turn, and its marks are the steps that were blocked.
        var shown = episode.Steps[step - 1];
        var turn = episode.Steps.Take(step).Where(item => (item.Turn, item.Actor) == (shown.Turn, shown.Actor)).ToList();
        Assert.EndsWith($"· Turn {shown.Turn} · {(shown.Actor == 1 ? "Hero" : $"Enemy {shown.Actor - 4}")}", position);
        var moves = turn.Count(item => item.Result == "moved");
        Assert.AreEqual(
            moves, page.FindAll(".map-trail").SingleOrDefault()?.GetAttribute("d")!.Count(sign => sign == 'L') ?? 0);
        Assert.HasCount(turn.Count(item => item.Result == "blocked"), page.FindAll(".map-bump"));
        Assert.HasCount(turn.Count(item => item.Result == "stayed"), page.FindAll(".map-stay"));
    }

    private static void AssertIsAt(IElement element, string x, string y, PositionDto cell, double offset) =>
        Assert.AreEqual(
            (Text(cell.X + offset), Text(TestEpisode.Height - 1 - cell.Y + offset)),
            (element.GetAttribute(x), element.GetAttribute(y)));

    private static string Text(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static void AssertTint(IRenderedComponent<MainLayout> page, string layer, IReadOnlyList<CellRunDto> cells)
    {
        var expected = cells.SelectMany(run => Enumerable.Range(run.From, run.To - run.From + 1)
            .Select(x => (TestEpisode.Height - 1 - run.Y, x)));
        Assert.IsTrue(DrawnVision.Read(page.FindAll(layer).Single()).SetEquals(expected), layer);
    }

    private static IElement GetSwitch(IRenderedComponent<MainLayout> page, string name) =>
        page.FindAll("label").Single(label => label.TextContent.Trim() == name).QuerySelector("input")!;
}
