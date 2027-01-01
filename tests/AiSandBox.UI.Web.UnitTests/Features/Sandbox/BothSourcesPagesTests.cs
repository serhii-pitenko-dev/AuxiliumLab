using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Shell;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>
/// Spec 0023, AC-25, AC-26 and AC-33, on the pages of a live run and of a recording: what the panel says of an actor with a trained model
/// and of one without.
/// </summary>
[TestClass]
public sealed class BothSourcesPagesTests
{
    private const int Length = 90;
    private const string NoModel = "No probabilities: this actor has no trained model.";
    private const string NoData = "No data: the probabilities of this move were not recorded.";

    private static readonly Guid Run = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private TestEpisode episode = new(Length, enemies: 2, heroHasModel: true);

    /// <summary>How many steps Host has played of the live run.</summary>
    private int played = Length;

    private string state = LiveRunStates.Completed;

    [TestMethod]
    [DataRow(true, true)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(false, false)]
    public async Task OnlyTheTrainedSideHasNumbersFromTheFirstStepOn(bool isLive, bool heroIsTrained)
    {
        episode = new TestEpisode(Length, enemies: 2, heroHasModel: heroIsTrained, enemiesHaveModel: !heroIsTrained);
        await using var context = CreateContext();
        var page = Open(context, isLive);

        foreach (var step in new[] { 0, 1, 40 })
        {
            await GoToAsync(page, step);
            foreach (var (name, id) in new[] { ("Hero", 1), ("Enemy 1", 5), ("Enemy 2", 6) })
            {
                page.ChooseActor(name);
                if (id == 1 != heroIsTrained)
                {
                    page.WaitForAssertion(() => Assert.Contains(NoModel, GetPanel(page)));
                    Assert.IsEmpty(page.FindAll(".journal-share, .journal-no-data"));
                    continue;
                }

                var next = episode.Steps.Skip(step).First(item => item.Actor == id);
                page.WaitForAssertion(() => Assert.Contains($"{name} · next move: step {next.Number}", GetPanel(page)));
                foreach (var share in MoveShares.Get(next.Probabilities!))
                {
                    Assert.Contains($"{share.Action} {share.Percent}", GetPanel(page));
                }
            }
        }
    }

    /// <summary>The model is a fact of the actors, so its deletion changes nothing here. Without numbers Host says so for each step.</summary>
    [TestMethod]
    public async Task OldRecordingHasNoDataOnlyForTheTrainedSide()
    {
        for (var index = 0; index < Length; index++)
        {
            episode.Steps[index] = episode.Steps[index] with { Probabilities = null };
        }

        for (var time = 0; time < 2; time++)
        {
            await using var context = CreateContext();
            var page = Open(context, isLive: false);
            foreach (var step in new[] { 0, 30 })
            {
                await GoToAsync(page, step);
                page.ChooseActor("Hero");
                page.WaitForAssertion(() => Assert.Contains(NoData, GetPanel(page)));
                page.ChooseActor("Enemy 2");
                page.WaitForAssertion(() => Assert.Contains(NoModel, GetPanel(page)));
                Assert.DoesNotContain("No data", page.Find(".actor-panel").TextContent);
            }
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task NextMoveWithoutDataIsNotReplacedByALaterOne(bool isLive)
    {
        var next = episode.Steps.Where(step => step.Actor == 1).ElementAt(4);
        episode.Steps[next.Number - 1] = next with { Probabilities = null };
        await using var context = CreateContext();
        var page = Open(context, isLive);
        await GoToAsync(page, next.Number - 1);

        page.WaitForAssertion(() => Assert.Contains($"Hero · next move: step {next.Number}", GetPanel(page)));
        Assert.Contains(NoData, GetPanel(page));
        await GoToAsync(page, next.Number);
        page.WaitForAssertion(() => Assert.DoesNotContain("No data", GetPanel(page)));
    }

    /// <summary>AC-25: the player is paused at the last played step all the time.</summary>
    [TestMethod]
    [DataRow(LiveRunStates.Completed)]
    [DataRow(LiveRunStates.Stopped)]
    [DataRow(LiveRunStates.Failed)]
    public async Task MoveOfARunThatGoesOnIsShownWhenItIsPlayed(string end)
    {
        // The hero has moved, and others follow before it moves again.
        int[] ofHero = [.. episode.Steps.Where(step => step.Actor == 1).Select(step => step.Number)];
        var (shown, next) = ofHero.Zip(ofHero.Skip(1)).First(pair => pair.Second - pair.First > 3);
        (played, state) = (shown, LiveRunStates.Running);
        await using var context = CreateContext();
        var page = Open(context, isLive: true);
        Assert.IsFalse(GetPlayer(page).IsPlaying);
        await GoToAsync(page, shown);
        page.WaitForAssertion(() => Assert.Contains("The next move is not played yet.", GetPanel(page)));

        // Only others have moved.
        played = next - 1;
        await context.AdvanceAsync(page, 5);
        Assert.Contains("The next move is not played yet.", GetPanel(page));

        played = next;
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.Contains($"Hero · next move: step {next}", GetPanel(page)));
        Assert.AreEqual(shown, GetPlayer(page).Shown);

        // The last step is the last one of the hero. Nothing more comes, however the run has ended.
        await GoToAsync(page, next);
        page.WaitForAssertion(() => Assert.Contains("The next move is not played yet.", GetPanel(page)));
        state = end;
        await context.AdvanceAsync(page, 5);
        page.WaitForAssertion(() => Assert.Contains("This actor does not move any more in this episode.", GetPanel(page)));
        await GoToAsync(page, shown);
        page.WaitForAssertion(() => Assert.Contains($"Hero · next move: step {next}", GetPanel(page)));
    }

    /// <summary>AC-33: answers and errors of a recording that was left.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LateAnswersOfAnotherRecordingChangeNothing(bool isRefused)
    {
        // With 50 enemies the next step of some of them is not among those that the player has.
        played = 5000;
        episode = new TestEpisode(played, enemies: 50, heroHasModel: true, enemiesHaveModel: true);
        var far = episode.Steps.Skip(2000).GroupBy(step => step.Actor).First(steps => steps.Key != 1 && steps.First().Number > 2100).Key;
        await using var context = CreateContext();
        var page = Open(context, isLive: false);
        await GoToAsync(page, 2000);
        var (old, held) = (episode, new List<(StepRangeDto Range, TaskCompletionSource<PagedListDto<ViewedStepDto>> Answer)>());
        context.Api.ActorSteps = (range, _) =>
        {
            held.Add((range, new TaskCompletionSource<PagedListDto<ViewedStepDto>>()));
            return held[^1].Answer.Task;
        };
        page.ChooseActor($"Enemy {far - 4}");
        page.WaitForAssertion(() => Assert.Contains("Reading the next move...", GetPanel(page)));
        page.WaitForAssertion(() => Assert.HasCount(2, held));

        context.Api.ActorSteps = (range, _) => Task.FromResult(episode.GetActorSteps(range));
        (episode, played) = (new TestEpisode(Length, enemies: 2, heroHasModel: true), Length);
        page.Click("Next");
        page.WaitForAssertion(() => Assert.Contains("Episode 2 ·", page.Markup));
        page.WaitForAssertion(() => Assert.Contains("Hero · next move: step 1", GetPanel(page)));
        await GoToAsync(page, 20);
        int[] ofHero = [.. episode.Steps.Where(step => step.Actor == 1).Select(step => step.Number)];
        AssertShowsTheHero();
        foreach (var (range, answer) in held)
        {
            await page.InvokeAsync(() =>
            {
                if (isRefused)
                {
                    answer.SetException(new ApiException(ErrorCodes.RecordingNotFound, 404));
                }
                else
                {
                    answer.SetResult(old.GetActorSteps(range));
                }
            });
        }

        AssertShowsTheHero();
        Assert.IsNull(GetPlayer(page).Failure);

        void AssertShowsTheHero()
        {
            page.WaitForAssertion(() => Assert.Contains($"Hero · next move: step {ofHero.First(step => step > 20)}", GetPanel(page)));
            page.WaitForAssertion(() => Assert.AreSequenceEqual(
                ofHero.Where(step => step <= 20).Reverse().Select(step => $"Step {step}"),
                page.FindAll("button.journal-line").Select(line => line.TextContent.Trim().Split(" · ")[0])));
        }
    }

    private UiTestContext CreateContext()
    {
        var series = TestData.CreateSeries(16, SeriesStates.Completed);
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.CurrentLiveRun = _ => Task.FromResult<LiveRunDto?>(CreateRun());
        context.Api.LiveRun = (_, _) => Task.FromResult(CreateRun());
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(new PagedListDto<SeriesDto>([series], 1));
        context.Api.Series = (_, _) => Task.FromResult(series);
        context.Api.Recordings = (_, _, _, _) => Task.FromResult(new RecordingListDto
        {
            Items = [.. Enumerable.Range(1, 2).Select(number => new RecordingSummaryDto
            {
                Episode = number, Outcome = "ExitReached", CaughtBy = null, Turns = 5, Steps = 30, AllSteps = played, BlockedSteps = 3,
                ShortestPath = 3, Seed = 5, Saved = TestData.Now,
            })],
            Total = 2,
            Maximum = 100,
            Matching = 2,
        });
        context.Api.Steps = (from, take, _) => Task.FromResult(episode.GetSteps(from, take, played));
        context.Api.ActorSteps = (range, _) => Task.FromResult(episode.GetActorSteps(range, played));
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step));
        return context;
    }

    private LiveRunDto CreateRun() => new()
    {
        Id = Run,
        State = state,
        Width = TestEpisode.Width,
        Height = TestEpisode.Height,
        BlockSharePercent = 20,
        MaxTurns = 100,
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
        Turns = state == LiveRunStates.Running ? null : 20,
        Outcome = state == LiveRunStates.Completed ? "ExitReached" : null,
        CaughtBy = null,
        Failure = state == LiveRunStates.Failed ? new LiveRunFailureDto("InvalidDecision", played + 1, "0123456789abcdef0123456789abcdef") : null,
    };

    private static IRenderedComponent<MainLayout> Open(UiTestContext context, bool isLive)
    {
        if (!isLive)
        {
            context.Services.GetRequiredService<NavigationManager>().NavigateTo("/recordings?series=16&episode=1");
        }

        var page = isLive ? context.RenderPage<RunPage>() : context.RenderPage<RecordingsPage>();
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        return page;
    }

    private static async Task GoToAsync(IRenderedComponent<MainLayout> page, int step)
    {
        await page.InvokeAsync(() => GetPlayer(page).GoToAsync(step));
        page.WaitForAssertion(() => Assert.AreEqual(step, GetPlayer(page).Shown));
    }

    private static EpisodePlayer GetPlayer(IRenderedComponent<MainLayout> page) =>
        page.FindComponent<EpisodePlayerView>().Instance.Player;

    private static string GetPanel(IRenderedComponent<MainLayout> page) => string.Join(
        ' ', page.Find(".actor-panel").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
