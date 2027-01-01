using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Spec 0023, requirement 18: the next move of the chosen actor.</summary>
[TestClass]
public sealed class NextMoveTests
{
    private const int Length = 5000;

    /// <summary>With 50 enemies there are more than 100 steps between two turns of an actor.</summary>
    private static readonly TestEpisode Crowded = new(Length, enemies: 50, heroHasModel: true, enemiesHaveModel: true);

    private readonly FakeTimeProvider clock = new();

    /// <summary>At step 2,000 the player does not have its next step: it reads 30 steps before it and 69 after it.</summary>
    private static int FarActor => Crowded.Steps.Skip(2000).GroupBy(step => step.Actor)
        .First(steps => steps.Key != 1 && steps.First().Number > 2100).Key;

    [TestMethod]
    public async Task FirstLaterStepIsFoundEverywhereWithAtMostOneRead()
    {
        var source = new FakeEpisodeSource(Crowded);
        using var player = Create(source, Length);
        await player.OpenAsync();
        int[] ofHero = [.. Crowded.Steps.Where(step => step.Actor == 1).Select(step => step.Number)];
        var gap = ofHero.Zip(ofHero.Skip(1)).MaxBy(pair => pair.Second - pair.First);
        Assert.IsGreaterThan(100, gap.Second - gap.First);

        foreach (var step in new[] { 0, gap.First, gap.First + 1, gap.Second - 1, gap.Second, 40, ofHero[^1] - 1, ofHero[^1], Length, 3 })
        {
            await player.GoToAsync(step);
            foreach (var (choice, id) in new[] { (ActorChoice.Hero, 1), (ActorChoice.Enemy(1), 5), (ActorChoice.Enemy(50), 54) })
            {
                source.Calls.Clear();
                player.Choose(choice);
                AssertIsNext(player, Crowded, id);
                Assert.IsLessThanOrEqualTo(1, source.Calls.Count, $"Step {step}: {string.Join(", ", source.Calls)}");
                Assert.IsTrue(source.Calls.All(call => call.StartsWith($"actor {id} from ", StringComparison.Ordinal)
                    && call.EndsWith(" 1", StringComparison.Ordinal)));
            }
        }
    }

    [TestMethod]
    public async Task EveryStepForwardAndBackShowsTheFirstLaterStep()
    {
        var episode = new TestEpisode(300, enemies: 3, heroHasModel: true, enemiesHaveModel: true);
        using var player = Create(new FakeEpisodeSource(episode), 300);
        await player.OpenAsync();
        player.Choose(ActorChoice.Enemy(2));
        while (player.CanStepForward)
        {
            await player.StepForwardAsync();
            AssertIsNext(player, episode, 6);
        }

        while (player.CanStepBack)
        {
            await player.StepBackAsync();
            AssertIsNext(player, episode, 6);
        }
    }

    [TestMethod]
    public async Task PlayingAtFullSpeedReadsAtMostOncePerMoveOfTheActor()
    {
        var source = new FakeEpisodeSource(Crowded);
        using var player = Create(source, Length);
        player.StepsPerSecond = null;
        await player.OpenAsync();
        player.Play();
        while (player.IsPlaying)
        {
            clock.Advance(TimeSpan.FromMilliseconds(1));
            AssertIsNext(player, Crowded, 1);
        }

        Assert.AreEqual(Length, player.Shown);
        var moves = Crowded.Steps.Count(step => step.Actor == 1);
        Assert.IsLessThanOrEqualTo(moves + 1, source.Calls.Count(call => call.StartsWith("actor", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ReasonsAreInTheirOrder()
    {
        var episode = new TestEpisode(60, enemies: 2, enemiesHaveModel: true);
        var source = new FakeEpisodeSource(episode);
        using var player = Create(source, 60);
        Assert.AreEqual(NextMoveState.Unknown, player.NextMove.State);
        await player.OpenAsync();
        Assert.AreEqual(NextMoveState.NoModel, player.NextMove.State);
        player.Choose(ActorChoice.All);
        Assert.AreEqual(NextMoveState.NoActor, player.NextMove.State);

        await player.GoToAsync(60);
        player.Choose(ActorChoice.Enemy(1));
        Assert.AreEqual(NextMoveState.NoMoreMoves, player.NextMove.State);
        Assert.IsNull(player.NextMove.Step);
        player.Choose(ActorChoice.Hero);
        Assert.AreEqual(NextMoveState.NoModel, player.NextMove.State);
        Assert.IsFalse(source.Calls.Any(call => call.StartsWith("actor", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task NextStepWithoutDataIsNotSkipped()
    {
        var episode = new TestEpisode(60, enemies: 1, heroHasModel: true);
        var first = episode.Steps.FindIndex(step => step.Actor == 1);
        episode.Steps[first] = episode.Steps[first] with { Probabilities = null };
        using var player = Create(new FakeEpisodeSource(episode), 60);
        await player.OpenAsync();

        Assert.AreEqual(NextMoveState.NoData, player.NextMove.State);
        Assert.AreEqual(first + 1, player.NextMove.Step!.Number);
        Assert.Contains("No data", ActorPanelTexts.GetReason(player.NextMove)!);
    }

    /// <summary>The player is paused all the time, and its own steps end before the last move.</summary>
    [TestMethod]
    public async Task MoveOfALiveRunIsShownWhenItArrivesAlsoAfterTheEnd()
    {
        var source = new FakeEpisodeSource(Crowded) { End = null };
        int[] ofHero = [.. Crowded.Steps.Where(step => step.Actor == 1).Select(step => step.Number)];
        var (shown, next) = ofHero.Zip(ofHero.Skip(1)).MaxBy(pair => pair.Second - pair.First);
        source.Played = shown + 1;
        using var player = new EpisodePlayer(source, new(source.Played, End: null), clock, exception => throw exception);
        await player.OpenAsync();
        await player.GoToAsync(shown);
        Assert.AreEqual(NextMoveState.NotPlayedYet, player.NextMove.State);

        // An answer from before the end: empty, although the last step is one of the hero.
        source.HoldsBack = true;
        source.Played = next - 1;
        player.Report(new(next - 1, End: null));
        Assert.AreEqual(NextMoveState.Reading, player.NextMove.State);
        player.Report(new(next, new EpisodeEnd(9)));
        source.HoldsBack = false;
        var call = source.Calls.Last(item => item.StartsWith("actor 1 from", StringComparison.Ordinal));
        // The fake answers with what is played at the moment of the answer.
        source.HoldsBack = true;
        source.Answer(call);
        Assert.AreEqual(NextMoveState.Reading, player.NextMove.State);
        source.Played = next;
        source.Answer(source.Calls.Last(item => item.StartsWith("actor 1 from", StringComparison.Ordinal)));

        Assert.AreEqual(NextMoveState.Known, player.NextMove.State);
        Assert.AreEqual(next, player.NextMove.Step!.Number);
    }

    /// <summary>AC-33: answers and errors of an actor, a step or an episode that was left.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LateAnswersChangeNothing(bool isRefused)
    {
        var source = new FakeEpisodeSource(Crowded);
        using var player = Create(source, Length);
        await player.OpenAsync();
        await player.GoToAsync(2000);
        source.HoldsBack = true;
        var far = ActorChoice.Enemy(FarActor - 4);
        player.Choose(far);
        Assert.AreEqual(NextMoveState.Reading, player.NextMove.State);
        var old = source.Calls[^1];
        source.StepsRefusal = isRefused ? new ApiException(ErrorCodes.RecordingNotFound, 404) : null;

        player.Choose(ActorChoice.All);
        source.Answer(old);
        Assert.AreEqual(NextMoveState.NoActor, player.NextMove.State);
        Assert.IsNull(player.Failure);

        // Another step: near the beginning, where the player has the next one.
        player.Choose(far);
        old = source.Calls[^1];
        source.HoldsBack = false;
        source.StepsRefusal = null;
        await player.GoToAsync(0);
        var state = (player.NextMove.State, player.NextMove.Step);
        source.StepsRefusal = isRefused ? new ApiException(ErrorCodes.RecordingNotFound, 404) : null;
        source.Answer(old);
        Assert.AreEqual(state, (player.NextMove.State, player.NextMove.Step));
        Assert.IsNull(player.NextMove.Failure);
    }

    [TestMethod]
    public async Task RefusedReadIsShownAsFailedAndTriedAgainAtAnotherStep()
    {
        var source = new FakeEpisodeSource(Crowded);
        using var player = Create(source, Length);
        await player.OpenAsync();
        await player.GoToAsync(2000);
        source.StepsRefusal = new ApiException(ErrorCodes.RecordingNotFound, 404);

        player.Choose(ActorChoice.Enemy(FarActor - 4));

        Assert.AreEqual(NextMoveState.Failed, player.NextMove.State);
        Assert.Contains("could not be read", ActorPanelTexts.GetReason(player.NextMove)!);
        Assert.IsNull(player.Failure);
        source.StepsRefusal = null;
        await player.StepForwardAsync();
        AssertIsNext(player, Crowded, FarActor);
    }

    private EpisodePlayer Create(FakeEpisodeSource source, int length) =>
        new(source, new EpisodeProgress(length, new EpisodeEnd(9)), clock, exception => throw exception);

    private static void AssertIsNext(EpisodePlayer player, TestEpisode episode, int actor)
    {
        var expected = episode.Steps.Skip(player.Shown).FirstOrDefault(step => step.Actor == actor);
        Assert.AreEqual(expected is null ? NextMoveState.NoMoreMoves : NextMoveState.Known, player.NextMove.State, $"Step {player.Shown}");
        Assert.AreSame(expected, player.NextMove.Step);
    }
}
