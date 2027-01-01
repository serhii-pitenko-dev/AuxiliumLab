using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Sandbox.Run;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Run;

/// <summary>Requirements 4 and 6 to 9 of spec 0005, the page.</summary>
[TestClass]
public sealed class RunPageTests
{
    private static readonly Guid FirstId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid SecondId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    private readonly TestEpisode episode = new(40);
    private readonly List<StartLiveRunDto> starts = [];

    /// <summary>What Host keeps, null when nothing.</summary>
    private LiveRunDto? kept;

    [TestMethod]
    public async Task StartPlaysTheNewLiveRunWithTheFieldsOfTheForm()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Assert.Contains("Host keeps no live run now.", page.Markup);

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, starts));

        Assert.AreEqual(new StartLiveRunDto
        {
            Width = 10, Height = 10, BlockSharePercent = 20, MaxTurns = 100, ActorSpeed = 3, VisionRadius = 5,
            Brain = "Random", Seed = null,
        }, starts.Single());
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        Assert.IsTrue(IsDisabled(page, "Run"));
        Assert.IsFalse(IsDisabled(page, "Stop simulation"));
        Assert.IsTrue(IsDisabled(page, "Save"));
        await AdvanceAsync(context, page, 1);
        page.WaitForAssertion(() => Assert.StartsWith("Step 5 of 40", GetPosition(page)));

        // Host is ready long before the UI has shown it: the next one can start.
        kept = kept! with { State = LiveRunStates.Completed, Turns = 20, Outcome = "ExitReached" };
        await AdvanceAsync(context, page, 5);
        page.WaitForAssertion(() => Assert.Contains("Host has played 40 steps, exit reached", page.Markup));
        Assert.IsFalse(IsDisabled(page, "Run"));
        Assert.IsFalse(HasButton(page, "Stop simulation"));
        Assert.IsFalse(IsDisabled(page, "Save"));
        await AdvanceAsync(context, page, 5);
        page.WaitForAssertion(() => Assert.Contains("Exit reached in 20 turns, 40 steps", page.Markup));
    }

    [TestMethod]
    public async Task KeptLiveRunIsShownWhenThePageOpens()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Stopped);

        var page = context.RenderPage<RunPage>();

        page.WaitForAssertion(() => Assert.Contains("Host has played 40 steps, stopped", page.Markup));
        Assert.StartsWith("Step 0 of 40", GetPosition(page));
        Assert.IsFalse(IsDisabled(page, "Run"));
        Assert.IsFalse(HasButton(page, "Stop simulation"));
        Assert.IsTrue(IsDisabled(page, "Save"));
        Assert.IsFalse(page.FindComponent<EpisodePlayerView>().Instance.Player.IsPlaying);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task StartWithoutAnAnswerIsNotSentAgainAndTheKeptOneIsShown(bool wasStarted)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        context.Api.StartLiveRun = (start, _) =>
        {
            starts.Add(start);
            kept = wasStarted ? Create(SecondId, LiveRunStates.Running) : null;
            throw new ApiException(ApiException.NoAnswer);
        };

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.AreEqual(2, CountCalls(context, "current live run")));
        if (wasStarted)
        {
            page.WaitForAssertion(() => Assert.Contains("still running", page.Markup));
            Assert.IsTrue(IsDisabled(page, "Run"));
        }
        else
        {
            page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
            Assert.Contains("Host keeps no live run now.", page.Markup);
        }

        await AdvanceAsync(context, page, 30);
        Assert.HasCount(1, starts);
        Assert.StartsWith("Live run: Could not confirm", context.History.Entries.First().Text);
    }

    [TestMethod]
    public async Task RefusedStartShowsTheOneThatIsRunning()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
        context.Api.StartLiveRun = (_, _) =>
        {
            // Started in another tab.
            kept = Create(SecondId, LiveRunStates.Running) with { Seed = 99 };
            throw new ApiException(ErrorCodes.LiveRunStateConflict, 409);
        };

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains("seed 99", page.Markup));
        Assert.IsTrue(IsDisabled(page, "Run"));
        Assert.IsFalse(IsDisabled(page, "Stop simulation"));
    }

    [TestMethod]
    public async Task LiveRunThatIsGoneIsANormalCase()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Running);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsTrue(IsDisabled(page, "Run")));

        kept = null;
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() => Assert.Contains("The live run is gone", page.Markup));
        Assert.IsFalse(IsDisabled(page, "Run"));
        Assert.IsFalse(HasButton(page, "Stop simulation"));
        Assert.IsTrue(IsDisabled(page, "Save"));
        Assert.IsEmpty(context.History.Entries);
        var calls = context.Api.Calls.Count;
        await AdvanceAsync(context, page, 30);
        Assert.HasCount(calls, context.Api.Calls);

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        Assert.DoesNotContain("The live run is gone", page.Markup);
    }

    [TestMethod]
    public async Task FailureIsShownAfterTheLastAppliedStep()
    {
        await using var context = CreateContext();
        const string TraceId = "0123456789abcdef0123456789abcdef";
        kept = Create(FirstId, LiveRunStates.Failed) with { Failure = new LiveRunFailureDto("InvalidDecision", 41, TraceId) };
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.Contains("Host has played 40 steps, failed at step 41", page.Markup));
        Assert.DoesNotContain(TraceId, page.Markup);

        await page.InvokeAsync(() => page.FindComponent<EpisodePlayerView>().Instance.Player.GoToAsync(40));

        page.WaitForAssertion(() => Assert.Contains(
            "Failed at step 41: The brain gave a decision that is not valid. (InvalidDecision)", page.Markup));
        Assert.Contains(TraceId, page.Markup);
        Assert.IsTrue(IsDisabled(page, "Save"));
    }

    [TestMethod]
    public async Task StopReadsTheStateAgain()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Running);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Stop simulation")));
        context.Api.StopLiveRun = _ =>
        {
            kept = Create(FirstId, LiveRunStates.Stopped);
            return Task.CompletedTask;
        };

        Click(page, "Stop simulation");

        page.WaitForAssertion(() => Assert.Contains("Host has played 40 steps, stopped", page.Markup));
        Assert.AreEqual(1, CountCalls(context, "stop live run"));
    }

    [TestMethod]
    [DataRow(LiveRunStates.Running, true)]
    [DataRow(LiveRunStates.Running, false)]
    [DataRow(LiveRunStates.Completed, true)]
    [DataRow(LiveRunStates.Stopped, true)]
    [DataRow(LiveRunStates.Failed, false)]
    public async Task CancelLeavesThePageAsWithoutALiveRun(string liveRunState, bool isKept)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetInput(page, "Width").ChangeAsync("12");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        kept = kept! with { State = liveRunState };
        await AdvanceAsync(context, page, 6);
        Assert.IsFalse(AreSettingsOpen(page));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        context.Api.CancelLiveRun = _ =>
        {
            kept = null;
            return isKept ? Task.CompletedTask : throw Gone();
        };

        Click(page, "Cancel");

        page.WaitForAssertion(() => AssertHasNoLiveRun(page));
        Assert.AreEqual("12", GetInput(page, "Width").GetAttribute("value"));
        Assert.IsFalse(player.IsPlaying);
        Assert.IsFalse(context.History.Entries.Any(entry => entry.Text.Contains("gone", StringComparison.Ordinal)));
        await AdvanceAsync(context, page, 20);
        AssertHasNoLiveRun(page);
        Assert.AreEqual(1, CountCalls(context, "cancel live run"));

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        Assert.AreEqual(12, starts[^1].Width);
        Assert.IsFalse(AreSettingsOpen(page));
    }

    [TestMethod]
    public async Task SpeedAndPauseAreKeptWhenALiveRunIsCancelled()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        await GetPlayerInput(page, "Steps per second").InputAsync("20");
        await GetPlayerInput(page, "Pause between turns, s").InputAsync("1.5");
        kept = null;
        Click(page, "Cancel");
        page.WaitForAssertion(() => AssertHasNoLiveRun(page));

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        Assert.AreEqual(20, player.StepsPerSecond);
        Assert.AreEqual(TimeSpan.FromSeconds(1.5), player.PauseBetweenTurns);
        Assert.AreEqual("20", GetPlayerInput(page, "Steps per second").GetAttribute("value"));
    }

    /// <summary>AC-4 of spec 0010.</summary>
    [TestMethod]
    public async Task PaceOfTheSettingsCountsFromTheFirstStep()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetSettingsInput(page, "Steps per second").InputAsync("1");
        await GetSettingsInput(page, "Pause between turns, s").InputAsync("2.5");

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        Assert.IsTrue(player.IsPlaying);
        Assert.AreEqual((1, TimeSpan.FromSeconds(2.5)), (player.StepsPerSecond, player.PauseBetweenTurns));
        await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(0.95)));
        Assert.AreEqual(0, player.Shown);
        await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(0.05)));
        Assert.AreEqual(1, player.Shown);

        // It counts at once, for the wait that is running.
        await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(0.3)));
        await GetSettingsInput(page, "Steps per second").InputAsync("2");
        await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(0.2)));
        Assert.AreEqual(2, player.Shown);
    }

    [TestMethod]
    public async Task PaceIsTheSameInTheSettingsAndAtThePlayer()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetSettingsSwitch(page).ChangeAsync(true);
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        Assert.IsNull(player.StepsPerSecond);

        await GetSettingsSwitch(page).ChangeAsync(false);
        Assert.AreEqual(5, player.StepsPerSecond);
        await GetPlayerInput(page, "Steps per second").InputAsync("20");
        Assert.AreEqual("20", GetSettingsInput(page, "Steps per second").GetAttribute("value"));
        await GetSettingsInput(page, "Pause between turns, s").InputAsync("1.5");
        Assert.AreEqual("1.5", GetPlayerInput(page, "Pause between turns, s").GetAttribute("value"));
        Assert.AreEqual((20, TimeSpan.FromSeconds(1.5)), (player.StepsPerSecond, player.PauseBetweenTurns));
    }

    [TestMethod]
    [DataRow("99", "99")]
    [DataRow("", "")]
    // MudNumericField empties a text that is no number when it is left. The error stays.
    [DataRow("fast", "")]
    public async Task WrongPaceStaysInItsFieldAndHindersNoRun(string text, string left)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetSettingsInput(page, "Steps per second").InputAsync(text);
        // As in a browser: the button and the other place take the focus.
        await GetSettingsInput(page, "Steps per second").BlurAsync(new FocusEventArgs());
        Assert.AreEqual("true", GetSettingsInput(page, "Steps per second").GetAttribute("aria-invalid"));

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        Assert.AreEqual(5, player.StepsPerSecond);
        Assert.AreEqual("5", GetPlayerInput(page, "Steps per second").GetAttribute("value"));

        // Only the same field of the other place replaces it.
        await GetPlayerInput(page, "Pause between turns, s").InputAsync("2");
        Assert.AreEqual(left, GetSettingsInput(page, "Steps per second").GetAttribute("value") ?? "");
        Assert.AreEqual("true", GetSettingsInput(page, "Steps per second").GetAttribute("aria-invalid"));
        await GetPlayerInput(page, "Steps per second").InputAsync("7");
        page.WaitForAssertion(() =>
            Assert.AreEqual("7", GetSettingsInput(page, "Steps per second").GetAttribute("value")));
        page.WaitForAssertion(() =>
            Assert.AreEqual("false", GetSettingsInput(page, "Steps per second").GetAttribute("aria-invalid")));
        Assert.AreEqual(7, player.StepsPerSecond);
    }

    /// <summary>The times of the first steps, with a pause longer than a step: nothing is applied only after the start.</summary>
    [TestMethod]
    public async Task FirstTurnsOfANewLiveRunHaveTheSpeedAndThePauseOfTheSettings()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Assert.AreEqual("5", GetSettingsInput(page, "Steps per second").GetAttribute("value"));
        Assert.AreEqual("0.0", GetSettingsInput(page, "Pause between turns, s").GetAttribute("value"));
        await GetSettingsInput(page, "Steps per second").InputAsync("10");
        await GetSettingsInput(page, "Pause between turns, s").InputAsync("2");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;

        var expected = new List<int>();
        for (var step = 1; step <= 12; step++)
        {
            var isNewTurn = step > 1 && episode.Steps[step - 1].Turn != episode.Steps[step - 2].Turn;
            expected.Add((expected.Count == 0 ? 0 : expected[^1]) + (isNewTurn ? 2000 : 100));
        }

        Assert.IsGreaterThan(3, episode.Steps[11].Turn);
        var shown = new List<int>();
        for (var time = 50; shown.Count < expected.Count && time <= expected[^1]; time += 50)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromMilliseconds(50)));
            if (player.Shown > shown.Count)
            {
                shown.Add(time);
            }
        }

        Assert.AreSequenceEqual(expected, shown);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task NumbersOfBeforeAreBackAfterAsFastAsPossible(bool isEndedAtThePlayer)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetSettingsInput(page, "Steps per second").InputAsync("12");
        await GetSettingsInput(page, "Pause between turns, s").InputAsync("1.5");
        await GetSettingsSwitch(page).ChangeAsync(true);
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        Assert.IsTrue(GetPlayerInput(page, "Steps per second").IsDisabled());
        for (var time = 0; time < 100; time++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromMilliseconds(1)));
        }

        // All 40 steps in a tenth of a second.
        Assert.AreEqual(40, player.Shown);

        await (isEndedAtThePlayer
            ? page.FindComponent<PlayerControls>().FindAll("label")
                .Single(label => label.TextContent.Trim() == "As fast as possible").QuerySelector("input")!
            : GetSettingsSwitch(page)).ChangeAsync(false);

        Assert.AreEqual((12, TimeSpan.FromSeconds(1.5)), (player.StepsPerSecond, player.PauseBetweenTurns));
        foreach (var get in new[] { GetSettingsInput, GetPlayerInput })
        {
            Assert.AreEqual("12", get(page, "Steps per second").GetAttribute("value"));
            Assert.AreEqual("1.5", get(page, "Pause between turns, s").GetAttribute("value"));
            Assert.IsFalse(get(page, "Steps per second").IsDisabled());
        }
    }

    /// <summary>In either place, it changes neither the player nor the other place, and the next live run begins as before.</summary>
    [TestMethod]
    [DataRow(true, "Steps per second", "0")]
    [DataRow(true, "Steps per second", "51")]
    [DataRow(true, "Pause between turns, s", "10.5")]
    [DataRow(true, "Pause between turns, s", "0.25")]
    [DataRow(false, "Steps per second", "0")]
    [DataRow(false, "Steps per second", "51")]
    [DataRow(false, "Pause between turns, s", "10.5")]
    [DataRow(false, "Pause between turns, s", "-1")]
    public async Task PaceOutsideItsLimitsChangesNeitherPlace(bool isAtThePlayer, string label, string wrong)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetSettingsInput(page, "Steps per second").InputAsync("7");
        await GetSettingsInput(page, "Pause between turns, s").InputAsync("3");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var (here, other) = isAtThePlayer ? ((GetPace)GetPlayerInput, (GetPace)GetSettingsInput) : (GetSettingsInput, GetPlayerInput);
        var before = other(page, label).GetAttribute("value");

        await here(page, label).InputAsync(wrong);

        Assert.AreEqual("true", here(page, label).GetAttribute("aria-invalid"));
        Assert.AreEqual(wrong, here(page, label).GetAttribute("value"));
        Assert.AreEqual(before, other(page, label).GetAttribute("value"));
        Assert.AreNotEqual("true", other(page, label).GetAttribute("aria-invalid"));
        AssertPace();

        kept = kept! with { State = LiveRunStates.Completed };
        await AdvanceAsync(context, page, 6);
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(2, starts));
        AssertPace();

        void AssertPace()
        {
            var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
            Assert.AreEqual((7, TimeSpan.FromSeconds(3)), (player.StepsPerSecond, player.PauseBetweenTurns));
        }
    }

    [TestMethod]
    public async Task ErrorsOutsideTheSettingsDoNotHinderANewPreset()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        await GetInput(page, "Seed").ChangeAsync("many");
        await GetInput(page, "Steps per second").InputAsync("99");

        page.GetButton("Save as preset").Click();

        page.WaitForElement(".mud-dialog input");
        Click(page, "Run");
        Assert.IsEmpty(starts);
    }

    [TestMethod]
    [DataRow("-1", -1, "vision whole map")]
    [DataRow("0", 0, "vision own cell only")]
    [DataRow("7", 7, "vision 7 cells")]
    public async Task VisionRadiusOfTheFormIsSentAndShown(string text, int radius, string shown)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Assert.Contains("-1 to 100, -1: the whole map", page.Markup);
        Assert.AreEqual("5", GetInput(page, "Vision radius").GetAttribute("value"));

        await GetInput(page, "Vision radius").ChangeAsync(text);
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains(shown, page.Markup));
        Assert.AreEqual(radius, starts.Single().VisionRadius);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LiveRunCannotBeSavedAfterItsModelIsDeletedUnlessItWasSaved(bool wasSaved)
    {
        await using var context = CreateContext();
        context.Api.SaveLiveRun = (_, _) => Task.FromResult(new SeriesStartedDto(16, 77));
        kept = Create(FirstId, LiveRunStates.Completed) with { Brain = "TrainedModel", ModelId = 3, ModelName = "Mine" };
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Save")));
        if (wasSaved)
        {
            Click(page, "Save");
            page.WaitForAssertion(() => Assert.Contains("Saved as series 16", page.Markup));
        }

        // It has ended long ago: only the deletion is new.
        kept = kept with { ModelDeleted = true };
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() => Assert.Contains("Mine (deleted)", page.Markup));
        Assert.AreEqual(!wasSaved, IsDisabled(page, "Save"));
    }

    [TestMethod]
    [DataRow("GoRight")]
    [DataRow("Random")]
    public async Task ChosenBrainIsSent(string brain)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();

        // The other one first, so that the default alone is not enough.
        UiTestContext.ChooseBrain(page, page, brain == "Random" ? "GoRight" : "Random");
        Assert.AreSequenceEqual([UiTestContext.RandomInList, UiTestContext.GoRightInList], UiTestContext.ChooseBrain(page, page, brain));
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(1, starts));
        Assert.AreEqual(brain, starts.Single().Brain);
    }

    [TestMethod]
    public async Task VisionRadiusOfThePresetIsSentAndAWrongOneIsNot()
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset with { VisionRadius = 8 }]);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.AreEqual("8", GetInput(page, "Vision radius").GetAttribute("value")));

        await GetInput(page, "Vision radius").ChangeAsync("101");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("Must be -1 to 100.", page.Markup));
        Assert.IsEmpty(starts);

        await GetInput(page, "Vision radius").ChangeAsync("8");
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, starts));
        Assert.AreEqual(8, starts.Single().VisionRadius);
    }

    [TestMethod]
    public async Task SwitchTakesTheTintAwayAlsoForTheNextLiveRun()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-vision")));

        await GetSwitch(page).ChangeAsync(false);
        Assert.IsEmpty(page.FindAll(".map-vision"));
        Assert.HasCount(1, page.FindAll(".map-actor"));
        await AdvanceAsync(context, page, 1);
        Assert.IsEmpty(page.FindAll(".map-vision"));
        kept = null;
        Click(page, "Cancel");
        page.WaitForAssertion(() => AssertHasNoLiveRun(page));
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindAll(".map-actor")));
        Assert.IsEmpty(page.FindAll(".map-vision"));

        await GetSwitch(page).ChangeAsync(true);
        Assert.HasCount(1, page.FindAll(".map-vision"));
        Assert.IsFalse(GetSwitch(page).IsDisabled());
    }

    [TestMethod]
    public async Task SwitchIsDisabledWhenTheActorSeesTheWholeMap()
    {
        await using var context = CreateContext();
        context.Api.Map = (step, _) => Task.FromResult(episode.GetMap(step) with { Visible = null, Explored = null });
        kept = Create(FirstId, LiveRunStates.Completed);

        var page = context.RenderPage<RunPage>();

        page.WaitForAssertion(() => Assert.IsTrue(GetSwitch(page).IsDisabled()));
        Assert.IsEmpty(page.FindAll(".map-vision"));
    }

    [TestMethod]
    public async Task CancelOfOneThatIsGoneSendsNothing()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Cancel")));
        kept = null;
        await AdvanceAsync(context, page, 5);
        page.WaitForAssertion(() => Assert.Contains("The live run is gone", page.Markup));
        var calls = context.Api.Calls.Count;

        Click(page, "Cancel");

        page.WaitForAssertion(() => AssertHasNoLiveRun(page));
        Assert.HasCount(calls, context.Api.Calls);
    }

    /// <summary>The state is being read when the cancel is sent, and its answer comes last.</summary>
    [TestMethod]
    public async Task AnswerOfAnOlderReadDoesNotBringACancelledLiveRunBack()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Running);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Cancel")));
        var read = new TaskCompletionSource<LiveRunDto>();
        var cancel = new TaskCompletionSource();
        context.Api.LiveRun = (_, _) => read.Task;
        context.Api.CancelLiveRun = _ => cancel.Task;
        await AdvanceAsync(context, page, 5);
        Assert.AreEqual(1, CountCalls(context, "live run"));

        Click(page, "Cancel");
        page.WaitForAssertion(() => Assert.IsTrue(IsDisabled(page, "Stop simulation")));
        Assert.IsTrue(IsDisabled(page, "Cancel"));
        Assert.IsTrue(IsDisabled(page, "Save"));
        Assert.IsTrue(IsDisabled(page, "Run"));

        var old = kept;
        kept = null;
        await page.InvokeAsync(cancel.SetResult);
        page.WaitForAssertion(() => AssertHasNoLiveRun(page));
        await page.InvokeAsync(() => read.SetResult(old));
        await AdvanceAsync(context, page, 10);

        AssertHasNoLiveRun(page);
        Assert.AreEqual(1, CountCalls(context, "cancel live run"));
    }

    [TestMethod]
    public async Task SaveAndRunWaitForTheAnswerOfACancel()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
        Assert.IsFalse(IsDisabled(page, "Save"));
        context.Api.CancelLiveRun = _ => new TaskCompletionSource().Task;

        Click(page, "Cancel");

        page.WaitForAssertion(() => Assert.IsTrue(IsDisabled(page, "Run")));
        Assert.IsTrue(IsDisabled(page, "Save"));
        Assert.IsTrue(IsDisabled(page, "Cancel"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelWithoutAnAnswerAsksHostWhatItKeeps(bool isKept)
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Cancel")));
        context.Api.CancelLiveRun = _ =>
        {
            kept = isKept ? kept : null;
            throw new ApiException(ApiException.NoAnswer);
        };

        Click(page, "Cancel");

        page.WaitForAssertion(() => Assert.AreEqual(2, CountCalls(context, "current live run")));
        Assert.StartsWith("Cancel: Could not confirm", context.History.Entries.First().Text);
        if (isKept)
        {
            page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
            Assert.IsFalse(IsDisabled(page, "Cancel"));
            Assert.Contains("seed 77", page.Markup);

            // Host was still busy with it.
            kept = null;
            await AdvanceAsync(context, page, 5);
        }

        page.WaitForAssertion(() => AssertHasNoLiveRun(page));
        await AdvanceAsync(context, page, 30);
        Assert.AreEqual(1, CountCalls(context, "cancel live run"));
    }

    [TestMethod]
    public async Task RefusedCancelLeavesTheLiveRun()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Cancel")));
        context.Api.CancelLiveRun = _ => throw new ApiException(ErrorCodes.Unexpected, 500);

        Click(page, "Cancel");

        page.WaitForAssertion(() => Assert.HasCount(1, context.History.Entries));
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Cancel")));
        Assert.Contains("seed 77", page.Markup);

        // It is gone later for another reason: it can still be looked at.
        kept = null;
        await AdvanceAsync(context, page, 5);
        page.WaitForAssertion(() => Assert.Contains("The live run is gone", page.Markup));
        Assert.HasCount(1, page.FindComponents<EpisodePlayerView>());
    }

    [TestMethod]
    public async Task CancelGoesOnWhenThePageIsLeft()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Running);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Cancel")));
        var cancel = new TaskCompletionSource();
        context.Api.CancelLiveRun = _ => cancel.Task;
        Click(page, "Cancel");

        page.Render(parameters => parameters.Add(layout => layout.Body, _ => { }));
        var calls = context.Api.Calls.Count;
        await page.InvokeAsync(cancel.SetResult);

        page.WaitForAssertion(() => Assert.Contains("The live run is cancelled.", page.Markup));
        await AdvanceAsync(context, page, 10);
        Assert.HasCount(calls, context.Api.Calls);
    }

    [TestMethod]
    public async Task SeedFieldSaysWhatIsPossible()
    {
        await using var context = CreateContext();

        var page = context.RenderPage<RunPage>();

        Assert.AreEqual("e.g. 12345", GetInput(page, "Seed").GetAttribute("placeholder"));
        Assert.Contains("Any whole number, up to 19 digits; empty: drawn by Host", page.Markup);
    }

    [TestMethod]
    public async Task SaveShowsTheLinkToTheNewSeries()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        context.Api.SaveLiveRun = (_, _) => Task.FromResult(new SeriesStartedDto(16, 77));
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Save")));

        Click(page, "Save");

        page.WaitForAssertion(() =>
            Assert.AreEqual("Saved as series 16", page.Find("a[href='/recordings?series=16']").TextContent.Trim()));
    }

    [TestMethod]
    public async Task RefusedValueIsShownUnderItsField()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        context.Api.StartLiveRun = (_, _) => throw TestData.Refused("width", "Not ten.");

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.Contains("Not ten.", page.Markup));
        Assert.IsFalse(IsDisabled(page, "Run"));
    }

    [TestMethod]
    public async Task SettingsCollapseAfterAStartAndKeepTheirValues()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Assert.IsTrue(AreSettingsOpen(page));
        await GetInput(page, "Width").ChangeAsync("12");

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        Assert.IsFalse(AreSettingsOpen(page));

        // The next start is sent with the same values, from the collapsed form.
        kept = kept! with { State = LiveRunStates.Completed };
        await AdvanceAsync(context, page, 5);
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.HasCount(2, starts));
        Assert.AreEqual(12, starts[1].Width);
        Assert.AreEqual(starts[0], starts[1]);
        Assert.IsFalse(AreSettingsOpen(page));
    }

    [TestMethod]
    public async Task SettingsStayAsTheUserHasSetThemUntilTheNextStart()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Running);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(AreSettingsOpen(page)));

        Click(page, "Settings");
        Assert.IsTrue(AreSettingsOpen(page));
        kept = kept with { State = LiveRunStates.Completed };
        await AdvanceAsync(context, page, 20);
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
        Assert.IsTrue(AreSettingsOpen(page));

        Click(page, "Run");
        page.WaitForAssertion(() => Assert.IsFalse(AreSettingsOpen(page)));
        await AdvanceAsync(context, page, 20);
        Assert.IsFalse(AreSettingsOpen(page));
    }

    [TestMethod]
    public async Task WrongFieldOpensTheSettings()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(AreSettingsOpen(page)));
        await GetInput(page, "Width").ChangeAsync("1000");
        Assert.IsFalse(AreSettingsOpen(page));

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.IsTrue(AreSettingsOpen(page)));
        Assert.AreEqual("true", GetInput(page, "Width").GetAttribute("aria-invalid"));
        Assert.IsEmpty(starts);
    }

    [TestMethod]
    public async Task RefusedValueOpensTheSettings()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(AreSettingsOpen(page)));
        context.Api.StartLiveRun = (_, _) => throw TestData.Refused("width", "Not ten.");

        Click(page, "Run");

        page.WaitForAssertion(() => Assert.IsTrue(AreSettingsOpen(page)));
        page.WaitForAssertion(() => Assert.Contains("Not ten.", page.Markup));
    }

    [TestMethod]
    public async Task LiveRunOfAnotherTabDoesNotCloseTheSettings()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.Contains("Host keeps no live run now.", page.Markup));

        kept = Create(SecondId, LiveRunStates.Running);
        await AdvanceAsync(context, page, 5);

        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        Assert.IsTrue(AreSettingsOpen(page));
    }

    [TestMethod]
    public async Task WithoutADatabaseTheBarStaysAndALiveRunWorks()
    {
        await using var context = CreateContext();
        context.Api.Presets = _ => throw TestData.NotReady();
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.Contains("Presets are not available", page.Markup));
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));

        // The player and the state of the live run are read all the time.
        await AdvanceAsync(context, page, 60);

        Assert.IsGreaterThan(5, CountCalls(context, "live run"));
        Assert.IsGreaterThan(5, CountCalls(context, "presets"));
        Assert.IsFalse(context.Services.GetRequiredService<ServerAvailability>().IsAvailable);
        Assert.AreEqual(ServerAvailability.UnavailableText, context.History.Entries.Single().Text);

        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        await AdvanceAsync(context, page, 5);
        page.WaitForAssertion(() =>
            Assert.IsTrue(context.Services.GetRequiredService<ServerAvailability>().IsAvailable));
    }

    [TestMethod]
    public async Task LeavingThePageStopsThePlayer()
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();
        Click(page, "Run");
        page.WaitForAssertion(() => Assert.Contains("seed 77", page.Markup));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        await AdvanceAsync(context, page, 1);
        Assert.IsTrue(player.IsPlaying);

        page.Render(parameters => parameters.Add(layout => layout.Body, _ => { }));

        Assert.IsFalse(player.IsPlaying);
        var (shown, calls) = (player.Shown, context.Api.Calls.Count);
        await AdvanceAsync(context, page, 30);
        Assert.AreEqual(shown, player.Shown);
        Assert.HasCount(calls, context.Api.Calls);
    }

    [TestMethod]
    public async Task FailureBeforeTheMapIsShownWithoutAMap()
    {
        await using var context = CreateContext();
        const string TraceId = "0123456789abcdef0123456789abcdef";
        kept = Create(FirstId, LiveRunStates.Failed) with
        {
            Steps = 0, AllSteps = 0, Turns = 0, Failure = new LiveRunFailureDto(ErrorCodes.Unexpected, 1, TraceId),
        };
        context.Api.Steps = (_, _, _) => Task.FromResult(new PagedListDto<ViewedStepDto>([], 0));
        context.Api.Map = (_, _) => throw new ApiException(ErrorCodes.StepNotPlayed, 404);

        var page = context.RenderPage<RunPage>();

        page.WaitForAssertion(() => Assert.Contains("Failed at step 1: Something unexpected went wrong.", page.Markup));
        Assert.Contains($"({ErrorCodes.Unexpected})", page.Markup);
        Assert.Contains(TraceId, page.Markup);
        Assert.IsEmpty(page.FindComponents<MapView>());
        Assert.StartsWith("There is no map", GetPosition(page));
        Assert.IsTrue(IsDisabled(page, "Save"));
        Assert.IsFalse(HasButton(page, "Stop simulation"));
        Assert.IsFalse(IsDisabled(page, "Run"));
        await AdvanceAsync(context, page, 10);
        Assert.IsEmpty(context.History.Entries);
    }

    [TestMethod]
    [DataRow(long.MinValue)]
    [DataRow(long.MaxValue)]
    public async Task WholeSeedIsSent(long seed)
    {
        await using var context = CreateContext();
        var page = context.RenderPage<RunPage>();

        await GetInput(page, "Seed").ChangeAsync(seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Click(page, "Run");

        page.WaitForAssertion(() => Assert.HasCount(1, starts));
        Assert.AreEqual(seed, starts[0].Seed);
    }

    /// <summary>The steps and maps for the player are reads of their own.</summary>
    [TestMethod]
    public async Task PlayerDoesNotMoveThePolling()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Run")));
        var player = page.FindComponent<EpisodePlayerView>().Instance.Player;
        var reads = new List<TimeSpan>();
        context.Api.LiveRun = (_, _) =>
        {
            reads.Add(context.Clock.GetUtcNow() - TestData.Now);
            return Task.FromResult(kept);
        };

        // Jumps with a read each, the player plays and the user steps.
        for (var second = 1; second <= 17; second++)
        {
            await AdvanceAsync(context, page, 1);
            await page.InvokeAsync(() => second % 3 == 0 ? player.StepBackAsync() : player.GoToAsync(second * 2));
            await page.InvokeAsync(player.Play);
        }

        Assert.AreSequenceEqual([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15)], reads);
    }

    /// <summary>The answer is lost because Host was restarted: it keeps nothing, also not what the page still shows.</summary>
    [TestMethod]
    public async Task StartWithoutAnAnswerDoesNotLeaveTheOldOneInPlace()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Completed);
        var page = context.RenderPage<RunPage>();
        page.WaitForAssertion(() => Assert.IsFalse(IsDisabled(page, "Save")));
        context.Api.StartLiveRun = (start, _) =>
        {
            starts.Add(start);
            kept = null;
            throw new ApiException(ApiException.NoAnswer);
        };

        Click(page, "Run");

        // At once, not only when the old one is polled.
        page.WaitForAssertion(() => Assert.Contains("The live run is gone", page.Markup));
        Assert.AreEqual(2, CountCalls(context, "current live run"));
        Assert.AreEqual(0, CountCalls(context, "live run"));
        Assert.IsTrue(IsDisabled(page, "Save"));
        Assert.IsFalse(IsDisabled(page, "Run"));
        Assert.HasCount(1, starts);
    }

    /// <summary>The steps can be there before the state of the live run is polled again.</summary>
    [TestMethod]
    public async Task ReadStepsAreCountedBeforeTheNextPoll()
    {
        await using var context = CreateContext();
        kept = Create(FirstId, LiveRunStates.Running) with { Steps = 0, AllSteps = 0 };

        var page = context.RenderPage<RunPage>();

        page.WaitForAssertion(() => Assert.StartsWith("Step 0 of 40", GetPosition(page)));
        page.WaitForAssertion(() => Assert.Contains("Host has played 40 steps, still running", page.Markup));
        Assert.IsFalse(page.Find("button[aria-label='One step forward']").IsDisabled());
        Assert.AreEqual(0, CountCalls(context, "live run"));
    }

    private UiTestContext CreateContext()
    {
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.Presets = _ => Task.FromResult<IReadOnlyList<PresetDto>>([TestData.DefaultPreset]);
        context.Api.CurrentLiveRun = _ => Task.FromResult(kept);
        context.Api.LiveRun = (id, _) => kept?.Id == id ? Task.FromResult(kept) : throw Gone();
        context.Api.StartLiveRun = (start, _) =>
        {
            starts.Add(start);
            kept = Create(SecondId, LiveRunStates.Running) with { VisionRadius = start.VisionRadius!.Value };
            return Task.FromResult(new LiveRunStartedDto(SecondId, 77));
        };
        context.Api.Steps = (from, take, _) =>
            kept is null ? throw Gone() : Task.FromResult(episode.GetSteps(from, take));
        context.Api.Map = (step, _) => kept is null ? throw Gone() : Task.FromResult(episode.GetMap(step));
        return context;
    }

    private static ApiException Gone() => new(ErrorCodes.LiveRunNotFound, 404);

    private LiveRunDto Create(Guid id, string state) => new()
    {
        Id = id,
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
        Steps = episode.Steps.Count,
        AllSteps = episode.Steps.Count,
        Turns = state == LiveRunStates.Running ? null : 20,
        Outcome = state == LiveRunStates.Completed ? "ExitReached" : null,
        CaughtBy = null,
        Failure = null,
    };

    /// <summary>In parts, so that the player makes its steps one after another.</summary>
    private static async Task AdvanceAsync(UiTestContext context, IRenderedComponent<MainLayout> page, int seconds)
    {
        for (var part = 0; part < seconds * 20; part++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromMilliseconds(50)));
        }
    }

    private static string GetPosition(IRenderedComponent<MainLayout> page) =>
        page.Find(".player-position").TextContent.Trim();

    /// <summary>As when the page is opened and Host keeps none.</summary>
    private static void AssertHasNoLiveRun(IRenderedComponent<MainLayout> page)
    {
        Assert.IsEmpty(page.FindComponents<EpisodePlayerView>());
        Assert.IsEmpty(page.FindComponents<MapView>());
        Assert.IsEmpty(page.FindComponents<JournalList>());
        Assert.Contains("Host keeps no live run now.", page.Markup);
        Assert.IsTrue(AreSettingsOpen(page));
        Assert.IsFalse(IsDisabled(page, "Run"));
        Assert.IsFalse(HasButton(page, "Cancel"));
        Assert.IsFalse(HasButton(page, "Save"));
        Assert.IsFalse(HasButton(page, "Stop simulation"));
    }

    /// <summary>What the button says and what the block does have to be the same.</summary>
    private static bool AreSettingsOpen(IRenderedComponent<MainLayout> page)
    {
        var isExpanded = page.FindComponents<MudCollapse>()
            .Single(item => item.FindAll("form").Count > 0).Instance.Expanded;
        Assert.AreEqual(isExpanded ? "true" : "false", GetButton(page, "Settings").GetAttribute("aria-expanded"));
        return isExpanded;
    }

    private static IElement GetInput(IRenderedComponent<MainLayout> page, string label) =>
        page.GetInput(label);

    private delegate IElement GetPace(IRenderedComponent<MainLayout> page, string label);

    /// <summary>The fields of the pace are also in the settings.</summary>
    private static IElement GetPlayerInput(IRenderedComponent<MainLayout> page, string label) =>
        page.FindComponent<PlayerControls>().GetInput(label);

    private static IElement GetSettingsInput(IRenderedComponent<MainLayout> page, string label) =>
        page.FindComponent<EpisodeSettingsFields>().GetInput(label);

    private static IElement GetSwitch(IRenderedComponent<MainLayout> page) =>
        page.FindAll("label").Single(label => label.TextContent.Trim() == "Show vision").QuerySelector("input")!;

    private static IElement GetSettingsSwitch(IRenderedComponent<MainLayout> page) =>
        page.FindComponent<EpisodeSettingsFields>().Find("input[type=checkbox]");

    private static int CountCalls(UiTestContext context, string call) => context.Api.Calls.Count(made => made == call);

    private static IElement GetButton(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll("button").Single(button => button.TextContent.Trim() == text);

    private static bool HasButton(IRenderedComponent<MainLayout> page, string text) =>
        page.FindAll("button").Any(button => button.TextContent.Trim() == text);

    private static bool IsDisabled(IRenderedComponent<MainLayout> page, string text) => GetButton(page, text).IsDisabled();

    // Not the asynchronous Click: it waits for the end of the command.
    private static void Click(IRenderedComponent<MainLayout> page, string text) => GetButton(page, text).Click();
}
