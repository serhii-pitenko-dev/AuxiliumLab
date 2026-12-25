using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Requirements 11 and 12 of spec 0005. The continuations of the fake clock run inside of its Advance.</summary>
[TestClass]
public sealed class EpisodePlayerTests
{
    private readonly FakeTimeProvider clock = new(TestData.Now);

    [TestMethod]
    public async Task EveryWayToAStepShowsTheSame()
    {
        var episode = new TestEpisode(1500, speed: 10);
        using var player = Create(new FakeEpisodeSource(episode));
        await player.OpenAsync();
        AssertShows(player, episode, 0);

        for (var step = 1; step <= 1500; step++)
        {
            await player.StepForwardAsync();
            AssertShows(player, episode, step);
        }

        Assert.IsTrue(player.IsAtEnd);
        Assert.IsFalse(player.CanStepForward);
        for (var step = 1499; step >= 0; step--)
        {
            await player.StepBackAsync();
            AssertShows(player, episode, step);
        }

        Assert.IsFalse(player.CanStepBack);
        await player.StepBackAsync();
        AssertShows(player, episode, 0);
        foreach (var step in new[] { 1, 700, 9, 1500, 1499, 0, 31, 30, 1000, 1001 })
        {
            await player.GoToAsync(step);
            AssertShows(player, episode, step);
        }
    }

    [TestMethod]
    public async Task StepsAndMapsAreReadOnlyWhenTheyAreNeeded()
    {
        var source = new FakeEpisodeSource(new TestEpisode(5000));
        using var player = Create(source);
        await player.OpenAsync();
        CollectionAssert.AreEqual(new List<string> { "map 0", "steps 1 100" }, source.Calls);

        await player.GoToAsync(60);
        await player.StepBackAsync();
        await player.StepForwardAsync();
        Assert.HasCount(2, source.Calls);

        await player.GoToAsync(550);
        CollectionAssert.AreEqual(new List<string> { "map 550", "steps 520 100" }, source.Calls[2..]);

        // Back over the border of what is kept: the steps before it are read in time, and no map.
        for (var back = 0; back < 100; back++)
        {
            await player.StepBackAsync();
        }

        Assert.AreEqual(450, player.Shown);
        CollectionAssert.AreEqual(new List<string> { "steps 420 100" }, source.Calls[4..]);
    }

    [TestMethod]
    public async Task NeverMoreThanAThousandStepsAreKept()
    {
        var episode = new TestEpisode(5000);
        var source = new FakeEpisodeSource(episode);
        using var player = Create(source);
        player.Changed += () => Assert.IsLessThanOrEqualTo(StepWindow.Capacity, player.KeptSteps);
        await player.OpenAsync();
        player.StepsPerSecond = null;
        player.Play();
        Advance(6);

        AssertShows(player, episode, 5000);
        Assert.IsFalse(player.IsPlaying);
        Assert.AreEqual(StepWindow.Capacity, player.KeptSteps);
        Assert.HasCount(1 + 50, source.Calls);

        while (player.CanStepBack)
        {
            await player.StepBackAsync();
            Assert.AreEqual(episode.GetCellAfter(player.Shown), player.Map!.Actors.Single().Cell);
            Assert.AreSequenceEqual(TestEpisode.GetVisible(player.Shown), player.Map.Visible!);
            Assert.AreSequenceEqual(TestEpisode.GetExplored(player.Shown), player.Map.Explored!.GetRuns());
        }

        Assert.HasCount(1, source.Calls.Where(call => call.StartsWith("map", StringComparison.Ordinal)).ToList());
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(10)]
    [DataRow(50)]
    public async Task PlaysWithTheChosenSpeed(int speed)
    {
        using var player = Create(new FakeEpisodeSource(new TestEpisode(500)));
        await player.OpenAsync();
        player.StepsPerSecond = speed;
        player.Play();

        Advance(0.9 / speed);
        Assert.AreEqual(0, player.Shown);
        Advance(4.2 / speed);
        Assert.AreEqual(5, player.Shown);

        player.Pause();
        Advance(60);
        Assert.AreEqual(5, player.Shown);

        player.Play();
        player.StepsPerSecond = 5;
        Advance(1);
        Assert.AreEqual(10, player.Shown);
    }

    /// <summary>
    /// AC-38: a speed of 10, a pause of 2 seconds and turns of at most 3 steps. A pause shorter than the time of a step counts
    /// for nothing.
    /// </summary>
    [TestMethod]
    [DataRow(2000, 2000, false)]
    [DataRow(2000, 2000, true)]
    [DataRow(500, 500, false)]
    [DataRow(50, 100, false)]
    [DataRow(0, 100, false)]
    [DataRow(0, 100, true)]
    public void TurnsBeginAfterThePause(int pause, int betweenTurns, bool isLive)
    {
        var episode = new TestEpisode(60);
        var source = new FakeEpisodeSource(episode);
        if (isLive)
        {
            source.End = null;
        }

        using var player = Create(source, new EpisodeProgress(isLive ? 0 : 60, source.End));
        player.StepsPerSecond = 10;
        player.PauseBetweenTurns = TimeSpan.FromMilliseconds(pause);
        var shown = Record(player);
        _ = player.OpenAsync();
        player.Play();
        Advance(60);

        var expected = new List<(int, int)>();
        var time = 0;
        foreach (var step in episode.Steps)
        {
            var isNewTurn = step.Number > 1 && step.Turn != episode.Steps[step.Number - 2].Turn;
            time += isNewTurn ? betweenTurns : 100;
            expected.Add((step.Number, time));
        }

        Assert.IsGreaterThan(15, episode.Steps[^1].Turn);
        Assert.AreSequenceEqual(expected, shown);
    }

    [TestMethod]
    public async Task ChangeOfThePauseCountsForTheWaitThatIsRunning()
    {
        var episode = new TestEpisode(60);
        using var player = Create(new FakeEpisodeSource(episode));
        await PlayToTheEndOfATurnAsync(player, episode);
        var last = player.Shown;

        // Longer: from the begin of the wait, not from the change.
        Advance(1);
        player.PauseBetweenTurns = TimeSpan.FromSeconds(5);
        Advance(3.99);
        Assert.AreEqual(last, player.Shown);
        Advance(0.01);
        Assert.AreEqual(last + 1, player.Shown);

        // Shorter than the time that has already passed: at once, and the next step is not hurried.
        await PlayToTheEndOfATurnAsync(player, episode);
        last = player.Shown;
        Advance(1.2);
        player.PauseBetweenTurns = TimeSpan.FromSeconds(1);
        Advance(0.002);
        Assert.AreEqual(last + 1, player.Shown);
        Advance(0.09);
        Assert.AreEqual(last + 1, player.Shown);
    }

    [TestMethod]
    public async Task ChangeOfTheSpeedCountsForTheWaitThatIsRunning()
    {
        var episode = new TestEpisode(60);
        using var player = Create(new FakeEpisodeSource(episode));
        await player.OpenAsync();
        player.StepsPerSecond = 1;
        player.Play();
        Advance(0.3);
        player.StepsPerSecond = 2;
        Advance(0.199);
        Assert.AreEqual(0, player.Shown);
        Advance(0.001);
        Assert.AreEqual(1, player.Shown);

        // The speed changes nothing about a pause, except that there is none with as fast as possible.
        await PlayToTheEndOfATurnAsync(player, episode);
        var last = player.Shown;
        player.StepsPerSecond = 50;
        Advance(1);
        Assert.AreEqual(last, player.Shown);
        player.StepsPerSecond = null;
        Advance(0.002);
        Assert.IsGreaterThan(last, player.Shown);
        Advance(0.1);
        Assert.IsTrue(player.IsAtEnd);
    }

    /// <summary>The step of the next turn comes from Host during the pause, or after it.</summary>
    [TestMethod]
    [DataRow(1000, 2000, 2000)]
    [DataRow(5000, 5001, 5510)]
    public async Task WaitingForHostAddsNothingToThePause(int played, int earliest, int latest)
    {
        var episode = new TestEpisode(60);
        var last = GetEndOfATurn(episode, after: 5);
        var source = new FakeEpisodeSource(episode) { Played = last, End = null };
        using var player = Create(source, new EpisodeProgress(0, End: null));
        player.StepsPerSecond = 10;
        _ = player.OpenAsync();
        player.Play();
        while (player.Shown < last)
        {
            Advance(0.001);
        }

        player.PauseBetweenTurns = TimeSpan.FromSeconds(2);
        var shown = Record(player);
        Advance(played / 1000.0);
        source.Played = 60;
        await Task.Yield();
        Advance(5);

        Assert.AreEqual(last + 1, shown[0].Step);
        Assert.IsInRange(earliest, latest, shown[0].Time);
        // A late step is not caught up with. The millisecond is what the browser gets for drawing.
        Assert.IsInRange(99, 100, shown[1].Time - shown[0].Time);
    }

    /// <summary>The browser gives a hidden tab the time only now and then.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(0.5)]
    public async Task LongDelayIsNotCaughtUpWith(double pause)
    {
        using var player = Create(new FakeEpisodeSource(new TestEpisode(500)));
        await player.OpenAsync();
        player.StepsPerSecond = 50;
        player.PauseBetweenTurns = TimeSpan.FromSeconds(pause);
        player.Play();
        Advance(0.02);
        Assert.AreEqual(1, player.Shown);

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.AreEqual(2, player.Shown);
        Advance(0.1);
        Assert.IsLessThanOrEqualTo(8, player.Shown);
    }

    [TestMethod]
    public async Task JumpDuringAPauseBeginsAnotherWait()
    {
        var episode = new TestEpisode(60);
        using var player = Create(new FakeEpisodeSource(episode));
        await PlayToTheEndOfATurnAsync(player, episode);
        Advance(1);

        // The initial state belongs to no turn, so there is no pause after it.
        await player.GoToAsync(0);
        Advance(0.099);
        Assert.AreEqual(0, player.Shown);
        Advance(0.001);
        Assert.AreEqual(1, player.Shown);
        Assert.IsTrue(player.IsPlaying);
    }

    [TestMethod]
    public async Task PlayingAsksForTheNextStepsWhenFewAreLeftAndOnlyOnce()
    {
        var source = new FakeEpisodeSource(new TestEpisode(500));
        using var player = Create(source);
        await player.OpenAsync();
        source.Calls.Clear();
        source.HoldsBack = true;
        player.StepsPerSecond = 10;
        player.Play();

        Advance(8);
        Assert.AreEqual(80, player.Shown);
        Assert.IsEmpty(source.Calls);
        Advance(0.1);
        CollectionAssert.AreEqual(new List<string> { "steps 101 100" }, source.Calls);

        // The answer takes long: the player waits at the last step that it has.
        Advance(5);
        Assert.AreEqual(100, player.Shown);
        Assert.IsTrue(player.IsPlaying);
        Assert.HasCount(1, source.Calls);
        source.Answer("steps 101 100");
        Advance(0.5);
        Assert.IsInRange(103, 106, player.Shown);
        Assert.HasCount(1, source.Calls);
    }

    [TestMethod]
    public async Task AnswersForAPlaceThatWasLeftAreDropped()
    {
        var episode = new TestEpisode(2000);
        var source = new FakeEpisodeSource(episode);
        using var player = Create(source);
        await player.OpenAsync();
        source.Calls.Clear();
        source.HoldsBack = true;
        await player.GoToAsync(81);
        player.StepsPerSecond = 10;
        player.Play();
        CollectionAssert.AreEqual(new List<string> { "steps 101 100" }, source.Calls);

        // Three jumps in a row. The answers come in the wrong order, the one that counts is not the last one.
        var first = player.GoToAsync(550);
        var second = player.GoToAsync(900);
        var third = player.GoToAsync(1200);
        AssertShows(player, episode, 81);
        Assert.AreEqual(1200, player.Target);
        source.Answer("map 900", "steps 870 100", "steps 101 100");
        AssertShows(player, episode, 81);
        source.Answer("map 1200", "steps 1170 100");
        await third;
        AssertShows(player, episode, 1200);
        source.Answer("map 550", "steps 520 100");
        await Task.WhenAll(first, second);
        AssertShows(player, episode, 1200);

        Advance(1);
        AssertShows(player, episode, 1210);
    }

    [TestMethod]
    public async Task JumpToKeptStepsEndsAJumpThatIsRunning()
    {
        var episode = new TestEpisode(2000);
        var source = new FakeEpisodeSource(episode);
        using var player = Create(source);
        await player.OpenAsync();
        source.HoldsBack = true;

        var jump = player.GoToAsync(900);
        await player.GoToAsync(20);
        source.Answer("map 900", "steps 870 100");
        await jump;

        AssertShows(player, episode, 20);
        Assert.IsNull(player.Target);
    }

    /// <summary>The steps from 1 are kept then, but none of them has what the actor sees in the initial state.</summary>
    [TestMethod]
    public async Task InitialStateIsReadWhenAJumpHasOvertakenItsFirstRead()
    {
        var episode = new TestEpisode(500);
        var source = new FakeEpisodeSource(episode) { HoldsBack = true };
        using var player = Create(source);
        var opening = player.OpenAsync();
        var jump = player.GoToAsync(2);
        // Both have asked for the same steps.
        source.Answer("map 2", "steps 1 100", "steps 1 100");
        await jump;
        source.Answer("map 0");
        await opening;
        AssertShows(player, episode, 2);
        await player.StepBackAsync();
        AssertShows(player, episode, 1);

        var back = player.StepBackAsync();
        AssertShows(player, episode, 1);
        Assert.AreEqual(0, player.Target);
        source.Answer("map 0", "steps 1 100");
        await back;
        AssertShows(player, episode, 0);

        // From now on it is known.
        source.Calls.Clear();
        await player.StepForwardAsync();
        AssertShows(player, episode, 1);
        await player.StepBackAsync();
        AssertShows(player, episode, 0);
        Assert.IsEmpty(source.Calls);
    }

    [TestMethod]
    public async Task WholeMapIsVisibleAtEveryStepWhenHostSaysSo()
    {
        var episode = new TestEpisode(40);
        var source = new FakeEpisodeSource(episode) { Map = step => episode.GetMap(step) with { Visible = null, Explored = null } };
        for (var index = 0; index < episode.Steps.Count; index++)
        {
            episode.Steps[index] = episode.Steps[index] with { Visible = null, NewlySeen = null };
        }

        using var player = Create(source);
        await player.OpenAsync();
        foreach (var step in new[] { 0, 1, 40, 0 })
        {
            await player.GoToAsync(step);
            Assert.AreEqual(step, player.Shown);
            Assert.IsNull(player.Map!.Visible);
            Assert.IsNull(player.Map.Explored);
        }
    }

    [TestMethod]
    public async Task ButtonsPressedDuringAJumpCountFromItsTarget()
    {
        var episode = new TestEpisode(2000);
        var source = new FakeEpisodeSource(episode);
        using var player = Create(source);
        await player.OpenAsync();
        source.HoldsBack = true;

        _ = player.GoToAsync(900);
        _ = player.StepBackAsync();
        var last = player.StepBackAsync();
        source.Answer("map 898", "steps 868 100");
        await last;

        AssertShows(player, episode, 898);
    }

    [TestMethod]
    public async Task WaitsForALiveRunAndPlaysItToTheEnd()
    {
        var episode = new TestEpisode(130);
        var source = new FakeEpisodeSource(episode) { Played = 30, End = null };
        using var player = Create(source, new EpisodeProgress(0, End: null));
        player.StepsPerSecond = 10;
        _ = player.OpenAsync();
        player.Play();
        Advance(4);

        Assert.AreEqual(30, player.Shown);
        Assert.IsTrue(player.IsPlaying);
        Assert.IsNull(player.Journal.End);
        source.Calls.Clear();
        Advance(1);
        CollectionAssert.AreEqual(
            new List<string> { "progress", "steps 31 100", "progress", "steps 31 100" }, source.Calls);

        // Host ends while the player waits. Everything is still shown, and then the last line.
        source.Played = 130;
        source.End = new EpisodeEnd(50, "TurnLimitReached");
        Advance(6);
        Assert.IsInRange(80, 90, player.Shown);
        Assert.IsNull(player.Journal.End);
        Advance(6);
        AssertShows(player, episode, 130);
        Assert.IsFalse(player.IsPlaying);
        Assert.AreEqual("Turn limit reached after 50 turns, 130 steps", player.Journal.End);
        var calls = source.Calls.Count;
        Advance(60);
        Assert.HasCount(calls, source.Calls);
    }

    [TestMethod]
    public async Task PausedPlayerDoesNotAskForStepsThatHostHasNotPlayed()
    {
        var source = new FakeEpisodeSource(new TestEpisode(130)) { Played = 30, End = null };
        using var player = Create(source, new EpisodeProgress(30, End: null));
        await player.OpenAsync();
        await player.GoToAsync(30);
        source.Calls.Clear();

        Advance(60);
        Assert.IsEmpty(source.Calls);
        Assert.IsFalse(player.CanStepForward);

        // The page has read the state.
        player.Report(new EpisodeProgress(130, new EpisodeEnd(50)));
        Assert.IsTrue(player.CanStepForward);
        await player.StepForwardAsync();
        Assert.AreEqual(31, player.Shown);
    }

    [TestMethod]
    public async Task ShownStepIsNeverAfterTheLastKnownOneOfALiveRun()
    {
        var source = new FakeEpisodeSource(new TestEpisode(500)) { Played = 354, End = null };
        using var player = Create(source, new EpisodeProgress(354, End: null));
        await player.OpenAsync();
        player.Changed += () => Assert.IsLessThanOrEqualTo(player.Progress.Steps, player.Shown);

        // Host has played on, but nobody has asked it for the state.
        source.Played = 400;
        await player.GoToAsync(354);

        Assert.AreEqual(400, player.Progress.Steps);
        Assert.IsTrue(player.CanStepForward);
        await player.StepForwardAsync();
        Assert.AreEqual(355, player.Shown);

        player.StepsPerSecond = 50;
        player.Play();
        Advance(0.4);
        Assert.IsInRange(374, 376, player.Shown);
        Assert.DoesNotContain("progress", source.Calls);
        Assert.DoesNotContain("waiting", PlayerTexts.GetPosition(player));
    }

    [TestMethod]
    public void WaitsUntilHostHasMadeTheMap()
    {
        var episode = new TestEpisode(10);
        var source = new FakeEpisodeSource(episode) { Played = 0, End = null, Map = _ => throw NotPlayed() };
        using var player = Create(source, new EpisodeProgress(0, End: null));
        _ = player.OpenAsync();
        Advance(3);
        Assert.IsNull(player.Map);
        Assert.IsNull(player.Failure);
        Assert.IsFalse(player.HasNoMap);

        source.Map = null;
        source.Played = 10;
        Advance(0.5);

        AssertShows(player, episode, 0);
    }

    [TestMethod]
    public void FailureBeforeTheMapIsShownWithoutAMap()
    {
        var source = new FakeEpisodeSource(new TestEpisode(0)) { End = null, Map = _ => throw NotPlayed() };
        using var player = Create(source, new EpisodeProgress(0, End: null));
        _ = player.OpenAsync();
        player.Play();
        Advance(0.2);
        source.End = new EpisodeEnd(0, Failure: new("InvalidEpisodeSetup", 1, "0123456789abcdef0123456789abcdef"));
        Advance(1);

        Assert.IsTrue(player.HasNoMap);
        Assert.IsNull(player.Failure);
        Assert.IsFalse(player.IsPlaying);
        Assert.StartsWith("Failed at step 1: ", player.Journal.End);
        Assert.Contains("(InvalidEpisodeSetup)", player.Journal.End!);
    }

    [TestMethod]
    public async Task RefusedReadEndsPlayingAndLeavesWhatIsShown()
    {
        var episode = new TestEpisode(500);
        var source = new FakeEpisodeSource(episode);
        using var player = Create(source);
        await player.OpenAsync();
        player.Play();
        source.Map = _ => throw new ApiException(ErrorCodes.RecordingNotFound, 404);

        await player.GoToAsync(400);

        Assert.AreEqual(ErrorCodes.RecordingNotFound, player.Failure?.Code);
        Assert.IsFalse(player.IsPlaying);
        Assert.IsNull(player.Target);
        AssertShows(player, episode, 0);
    }

    [TestMethod]
    public async Task ClosedPlayerDoesNothing()
    {
        var source = new FakeEpisodeSource(new TestEpisode(500));
        var player = Create(source);
        await player.OpenAsync();
        player.Play();
        source.HoldsBack = true;
        var jump = player.GoToAsync(400);
        var changes = 0;
        player.Changed += () => changes++;

        player.Dispose();
        changes = 0;
        source.Answer("map 400", "steps 370 100");
        await jump;
        Advance(60);
        player.Fail(new ApiException(ErrorCodes.RecordingNotFound, 404));

        Assert.AreEqual(0, player.Shown);
        Assert.AreEqual(0, changes);
        Assert.HasCount(4, source.Calls);
    }

    /// <summary>The steps that are shown from now on, with the milliseconds until each of them.</summary>
    private List<(int Step, int Time)> Record(EpisodePlayer player)
    {
        var begin = clock.GetUtcNow();
        var last = player.Shown;
        var shown = new List<(int Step, int Time)>();
        player.Changed += () =>
        {
            if (player.Shown != last)
            {
                last = player.Shown;
                shown.Add((last, (int)(clock.GetUtcNow() - begin).TotalMilliseconds));
            }
        };
        return shown;
    }

    /// <summary>Then the player has just begun to wait for the next turn, for 2 seconds.</summary>
    private async Task PlayToTheEndOfATurnAsync(EpisodePlayer player, TestEpisode episode)
    {
        await player.OpenAsync();
        player.StepsPerSecond = 10;
        player.PauseBetweenTurns = TimeSpan.Zero;
        player.Play();
        var last = GetEndOfATurn(episode, after: 5);
        while (player.Shown < last)
        {
            Advance(0.001);
        }

        player.PauseBetweenTurns = TimeSpan.FromSeconds(2);
    }

    /// <summary>The last step of a turn of more than one step, before another such turn.</summary>
    private static int GetEndOfATurn(TestEpisode episode, int after)
    {
        var steps = episode.Steps;
        return Enumerable.Range(after, steps.Count - after - 2).First(number =>
            steps[number - 2].Turn == steps[number - 1].Turn
            && steps[number].Turn != steps[number - 1].Turn
            && steps[number].Turn == steps[number + 1].Turn);
    }

    /// <summary>In parts of a millisecond, like real time: one large part would be one tick of the player.</summary>
    private void Advance(double seconds)
    {
        for (var left = Math.Round(seconds * 1000); left > 0; left--)
        {
            clock.Advance(TimeSpan.FromMilliseconds(1));
        }
    }

    /// <summary>Map with vision, trail and position, compared with what the episode itself says.</summary>
    private static void AssertShows(EpisodePlayer player, TestEpisode episode, int step)
    {
        Assert.AreEqual(step, player.Shown);
        var expected = episode.GetMap(step).Objects.Select(item => (item.Id!.Value, item.Kind!, item.X!.Value, item.Y!.Value));
        var shown = player.Map!.Things.Concat(player.Map.Actors)
            .Select(item => (item.Id, item.Kind, item.Cell.X, item.Cell.Y));
        CollectionAssert.AreEquivalent(expected.ToList(), shown.ToList());
        Assert.AreSequenceEqual(TestEpisode.GetVisible(step), player.Map.Visible!);
        Assert.AreSequenceEqual(TestEpisode.GetExplored(step), player.Map.Explored!.GetRuns());

        var turn = step == 0 ? 0 : episode.Steps[step - 1].Turn;
        var ofTurn = episode.Steps.Take(step).Where(item => item.Turn == turn).ToList();
        CollectionAssert.AreEqual(Trail.From(ofTurn).Cells.ToList(), player.Trail.Cells.ToList());
        CollectionAssert.AreEqual(Trail.From(ofTurn).Bumps.ToList(), player.Trail.Bumps.ToList());
        Assert.AreEqual(Trail.From(ofTurn).Stay, player.Trail.Stay);
    }

    private static ApiException NotPlayed() => new(ErrorCodes.StepNotPlayed, 404);

    private EpisodePlayer Create(FakeEpisodeSource source, EpisodeProgress? progress = null) =>
        new(source, progress ?? new EpisodeProgress(source.Played, source.End), clock, exception => throw exception);
}
