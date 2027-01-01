using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Shell;
using AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>Spec 0023, requirements 15 to 21, on the page of a recording.</summary>
[TestClass]
public sealed class ChosenActorPagesTests
{
    private const int Length = 90;

    private TestEpisode episode = new(Length, enemies: 3, enemiesHaveModel: true);

    [TestMethod]
    public async Task ListAndClickGiveTheSameAndAnotherRecordingBeginsWithTheHero()
    {
        await using var context = CreateContext();
        var page = Open(context);
        AssertIsChosen(page, ActorChoice.Hero, episode.GetCellAfter(0));
        Assert.Contains("this actor has no trained model", GetPanel(page));

        page.ChooseActor("Enemy 2");
        AssertIsChosen(page, ActorChoice.Enemy(2), episode.GetEnemyAfter(2, 0));
        var chosenInList = GetPanel(page);
        await ClickAsync(page, episode.GetEnemyAfter(3, 0));
        AssertIsChosen(page, ActorChoice.Enemy(3), episode.GetEnemyAfter(3, 0));
        await ClickAsync(page, new PositionDto(5, 0));
        AssertIsChosen(page, ActorChoice.Enemy(3), episode.GetEnemyAfter(3, 0));
        await ClickAsync(page, episode.GetEnemyAfter(2, 0));
        AssertIsChosen(page, ActorChoice.Enemy(2), episode.GetEnemyAfter(2, 0));
        Assert.AreEqual(chosenInList, GetPanel(page));

        foreach (var step in new[] { 1, 2, 30, 29, Length })
        {
            await page.InvokeAsync(() => GetPlayer(page).GoToAsync(step));
            AssertIsChosen(page, ActorChoice.Enemy(2), episode.GetEnemyAfter(2, step));
        }

        page.ChooseActor("All");
        Assert.IsEmpty(page.FindAll(".map-highlight"));
        Assert.Contains("Choose one actor", GetPanel(page));

        page.ChooseActor("Enemy 1");
        page.Click("Next");
        page.WaitForAssertion(() => Assert.Contains("Episode 2 ·", page.Markup));
        page.WaitForAssertion(() => AssertIsChosen(page, ActorChoice.Hero, episode.GetCellAfter(0)));
    }

    [TestMethod]
    public async Task JournalAndPanelShowTheNineNumbersAndTheLineMarksTheAction()
    {
        await using var context = CreateContext();
        var page = Open(context);
        page.ChooseActor("Enemy 1");
        page.WaitForAssertion(() => Assert.Contains("Enemy 1 has not moved yet.", page.Markup));
        var own = episode.Steps.Where(step => step.Actor == 5).ToList();
        await page.InvokeAsync(() => GetPlayer(page).GoToAsync(own[1].Number));

        page.WaitForAssertion(() => Assert.HasCount(2, page.FindAll("button.journal-line")));
        var lines = page.FindAll("button.journal-line");
        for (var index = 0; index < 2; index++)
        {
            var step = own[1 - index];
            Assert.StartsWith($"Step {step.Number} · ", lines[index].TextContent.Trim());
            var expected = MoveShares.Get(step.Probabilities!);
            Assert.AreSequenceEqual(
                expected.Select(share => share.Sign + share.Percent),
                lines[index].QuerySelectorAll(".journal-share").Select(share => string.Concat(share.TextContent.Where(sign => !char.IsWhiteSpace(sign)))));
            Assert.StartsWith(
                expected.Single(share => share.Action == step.Action).Sign,
                lines[index].QuerySelectorAll(".journal-share-made").Single().TextContent.Trim());
        }

        var panel = GetPanel(page);
        Assert.Contains($"Enemy 1 · next move: step {own[2].Number}", panel);
        foreach (var share in MoveShares.Get(own[2].Probabilities!))
        {
            Assert.Contains($"{share.Action} {share.Percent}", panel);
        }

        // All: the lines of before.
        page.ChooseActor("All");
        page.WaitForAssertion(() => Assert.HasCount(Math.Min(own[1].Number, 100), page.FindAll("button.journal-line")));
        Assert.IsEmpty(page.FindAll(".journal-share, .journal-no-data"));
    }

    [TestMethod]
    public async Task OldRecordingSaysNoDataAndNeverZero()
    {
        for (var index = 0; index < Length; index++)
        {
            episode.Steps[index] = episode.Steps[index] with { Probabilities = null };
        }

        await using var context = CreateContext();
        var page = Open(context);
        page.ChooseActor("Enemy 1");
        await page.InvokeAsync(() => GetPlayer(page).GoToAsync(30));

        page.WaitForAssertion(() => Assert.IsNotEmpty(page.FindAll("button.journal-line")));
        Assert.IsTrue(page.FindAll("button.journal-line").All(line => line.TextContent.Contains("No data", StringComparison.Ordinal)));
        Assert.Contains("No data", GetPanel(page));
        Assert.DoesNotContain("%", GetPanel(page));
    }

    /// <summary>Without enemies there is nothing to choose, and no read beside those of the player.</summary>
    [TestMethod]
    public async Task OnlyActorIsTheChosenOne()
    {
        episode = new TestEpisode(Length, heroHasModel: true);
        await using var context = CreateContext();
        var page = Open(context);
        await page.InvokeAsync(() => GetPlayer(page).GoToAsync(4));

        Assert.IsEmpty(page.FindComponents<MudSelect<ActorChoice>>());
        Assert.HasCount(1, page.FindAll(".map-highlight"));
        Assert.Contains("Actor 1 · next move: step 5", GetPanel(page));
        page.WaitForAssertion(() => Assert.HasCount(4, page.FindAll(".journal-share-made")));
        Assert.IsFalse(context.Api.Calls.Any(call => call.StartsWith("actor", StringComparison.Ordinal)));
    }

    private UiTestContext CreateContext()
    {
        var series = TestData.CreateSeries(16, SeriesStates.Completed);
        var context = new UiTestContext();
        context.Services.AddScoped<IResizeObserverFactory, MapViewTests.FixedSizeObserverFactory>();
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([series], 1));
        context.Api.Series = (_, _) => Task.FromResult(series);
        context.Api.Recordings = (_, _, _, _) => Task.FromResult(new RecordingListDto
        {
            Items = [.. Enumerable.Range(1, 2).Select(number => new RecordingSummaryDto
            {
                Episode = number, Outcome = "ExitReached", CaughtBy = null, Turns = 5, Steps = 30, AllSteps = Length, BlockedSteps = 3,
                ShortestPath = 3, Seed = 5, Saved = TestData.Now,
            })],
            Total = 2,
            Maximum = 100,
            Matching = 2,
        });
        context.Api.Steps = (from, take, _) => Task.FromResult(episode.GetSteps(from, take));
        context.Api.ActorSteps = (range, _) => Task.FromResult(episode.GetActorSteps(range));
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step));
        return context;
    }

    private static IRenderedComponent<MainLayout> Open(UiTestContext context)
    {
        context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=16&episode=1");
        var page = context.RenderPage<RecordingsPage>();
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        return page;
    }

    private static EpisodePlayer GetPlayer(IRenderedComponent<MainLayout> page) =>
        page.FindComponent<EpisodePlayerView>().Instance.Player;

    private static string GetPanel(IRenderedComponent<MainLayout> page) => string.Join(
        ' ', page.Find(".actor-panel").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static void AssertIsChosen(IRenderedComponent<MainLayout> page, ActorChoice choice, PositionDto cell)
    {
        Assert.AreEqual($"{choice}", page.GetValue("Actor"));
        Assert.AreEqual(choice, GetPlayer(page).Choice);
        var ring = page.FindAll(".map-highlight").Single();
        Assert.AreEqual(
            (Text(cell.X + 0.5), Text(TestEpisode.Height - 0.5 - cell.Y)), (ring.GetAttribute("cx"), ring.GetAttribute("cy")));

        static string Text(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    /// <summary>The map has 400 x 300 pixels.</summary>
    private static async Task ClickAsync(IRenderedComponent<MainLayout> page, PositionDto cell)
    {
        await page.Find(".map-pointer").TriggerEventAsync("onpointerup", new PointerEventArgs
        {
            OffsetX = (cell.X + 0.5) * 400 / TestEpisode.Width,
            OffsetY = (TestEpisode.Height - 0.5 - cell.Y) * 300 / TestEpisode.Height,
        });
        await page.Find(".map-pointer").ClickAsync();
    }
}
