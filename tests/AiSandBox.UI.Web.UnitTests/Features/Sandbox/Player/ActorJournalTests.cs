using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Spec 0023, requirements 16 and 17: the journal of any actor. That of the hero: <see cref="HeroJournalTests"/>.</summary>
[TestClass]
public sealed class ActorJournalTests : IDisposable
{
    private const int Length = 9000;

    private readonly TestEpisode episode = new(Length, enemies: 50, enemiesHaveModel: true);
    private readonly FakeEpisodeSource source;
    private readonly EpisodePlayer player;

    public ActorJournalTests()
    {
        source = new FakeEpisodeSource(episode);
        player = new EpisodePlayer(
            source, new EpisodeProgress(Length, new EpisodeEnd(9)), new FakeTimeProvider(), exception => throw exception);
    }

    public required TestContext TestContext { get; init; }

    public void Dispose() => player.Dispose();

    [TestMethod]
    public async Task EveryActorHasExactlyItsStepsWithItsProbabilities()
    {
        await player.OpenAsync();
        foreach (var step in new[] { 0, 1, 60, Length, 4321 })
        {
            await player.GoToAsync(step);
            foreach (var number in new[] { 1, 27, 50, 0 })
            {
                player.Choose(number == 0 ? ActorChoice.Hero : ActorChoice.Enemy(number));
                var id = number == 0 ? 1 : number + 4;
                source.Calls.Clear();
                var page = await GetAsync(0, 30);

                Assert.AreSequenceEqual(GetExpected(id, step).Take(30), page.Lines.Select(line => line.Step));
                Assert.IsLessThanOrEqualTo(1, source.Calls.Count);
                // The hero has no model here, so there is nothing to show or to miss.
                Assert.IsTrue(page.Lines.All(line => number == 0
                    ? line.Move is null
                    : line.Move!.Probabilities!.SequenceEqual(TestEpisode.GetProbabilities(line.Step))));
            }
        }

        player.Choose(ActorChoice.All);
        var all = await GetAsync(0, 30);
        Assert.AreSequenceEqual(Enumerable.Range(4292, 30).Reverse(), all.Lines.Select(line => line.Step));
        Assert.IsTrue(all.Lines.All(line => line.Move is null));
    }

    /// <summary>AC-33: from A to B to all, and then the old answers or errors come.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LateAnswersOfAnotherActorChangeNothing(bool isRefused)
    {
        await player.OpenAsync();
        await player.GoToAsync(8000);
        player.Choose(ActorChoice.Enemy(1));
        source.HoldsBack = true;
        var first = GetAsync(0, 20);
        player.Choose(ActorChoice.Enemy(2));
        Assert.IsEmpty((await first).Lines);
        var second = GetAsync(0, 20);
        player.Choose(ActorChoice.All);
        Assert.IsEmpty((await second).Lines);
        source.StepsRefusal = isRefused ? new ApiException(ErrorCodes.RecordingNotFound, 404) : null;
        source.Answer("actor 5 before 8001 100", "actor 6 before 8001 100");

        Assert.IsNull(player.Failure);
        Assert.AreEqual(8000, (await GetAsync(0, 20)).Lines[0].Step);
    }

    /// <summary>The list waits for the lines of a step that is not shown any more.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LateAnswerOfAnotherStepGivesTheLinesOfTheShownOne(bool isRefused)
    {
        await player.OpenAsync();
        await player.GoToAsync(8000);
        player.Choose(ActorChoice.Enemy(1));
        source.HoldsBack = true;
        var lines = GetAsync(0, 20);
        source.HoldsBack = false;
        await player.GoToAsync(40);
        source.StepsRefusal = isRefused ? new ApiException(ErrorCodes.RecordingNotFound, 404) : null;
        source.HoldsBack = true;
        source.Answer("actor 5 before 8001 100");
        source.StepsRefusal = null;
        source.Answer(source.Calls[^1]);

        var page = await lines;

        Assert.AreSequenceEqual(GetExpected(5, 40), page.Lines.Select(line => line.Step));
        Assert.AreEqual(40, player.Shown);
        Assert.IsNull(player.Failure);
    }

    private Task<JournalPage> GetAsync(int start, int count) =>
        player.Journal.GetLinesAsync(start, count, TestContext.CancellationToken);

    private IEnumerable<int> GetExpected(int actor, int shown) =>
        episode.Steps.Take(shown).Where(step => step.Actor == actor).Select(step => step.Number).Reverse();
}
