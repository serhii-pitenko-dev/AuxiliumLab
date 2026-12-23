using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Requirements 11 and 12 of spec 0005, the lines of the journal.</summary>
[TestClass]
public sealed class JournalTests : IDisposable
{
    private readonly TestEpisode episode = new(5000);
    private readonly FakeEpisodeSource source;
    private readonly EpisodePlayer player;

    public JournalTests()
    {
        source = new FakeEpisodeSource(episode);
        player = new EpisodePlayer(
            source, new EpisodeProgress(5000, new EpisodeEnd(9)), new FakeTimeProvider(), exception => throw exception);
    }

    public required TestContext TestContext { get; init; }

    public void Dispose() => player.Dispose();

    [TestMethod]
    public async Task NewestLineIsTheShownStep()
    {
        await player.OpenAsync();
        Assert.IsEmpty(await GetAsync(0, 10));

        await player.GoToAsync(4);

        Assert.AreEqual(4, player.Journal.Count);
        AssertLines(await GetAsync(0, 10), 4, 1);
        AssertLines(await GetAsync(1, 2), 3, 2);
        Assert.HasCount(2, source.Calls);
        Assert.IsNull(player.Journal.End);
        await player.GoToAsync(5000);
        Assert.AreEqual("Stopped after 5,000 steps", player.Journal.End);
    }

    [TestMethod]
    public async Task LinesFarFromTheShownStepAreReadInPiecesAndOnlyOnce()
    {
        await player.OpenAsync();
        await player.GoToAsync(5000);
        source.Calls.Clear();

        AssertLines(await GetAsync(0, 40), 5000, 4961);
        CollectionAssert.AreEqual(new List<string> { "steps 4901 100" }, source.Calls);
        AssertLines(await GetAsync(85, 30), 4915, 4886);
        AssertLines(await GetAsync(90, 30), 4910, 4881);
        CollectionAssert.AreEqual(new List<string> { "steps 4901 100", "steps 4801 100" }, source.Calls);
    }

    [TestMethod]
    public async Task NeverMoreThanAThousandLinesAreKept()
    {
        await player.OpenAsync();
        await player.GoToAsync(5000);

        for (var start = 0; start < 5000; start += 25)
        {
            AssertLines(await GetAsync(start, 40), 5000 - start, Math.Max(1, 5000 - start - 39));
            Assert.IsLessThanOrEqualTo(StepPieces.PieceSize * StepPieces.MaxPieces, player.Journal.KeptSteps);
        }

        // The end of the list is near, its beginning was dropped.
        source.Calls.Clear();
        await GetAsync(4950, 40);
        Assert.IsEmpty(source.Calls);
        AssertLines(await GetAsync(60, 40), 4940, 4901);
        Assert.HasCount(1, source.Calls);
    }

    [TestMethod]
    public async Task PieceIsReadOnceForManyWaitsAlsoWhenTheyAreGivenUp()
    {
        await player.OpenAsync();
        await player.GoToAsync(5000);
        source.Calls.Clear();
        source.HoldsBack = true;
        using var scrolledOn = new CancellationTokenSource();

        var givenUp = player.Journal.GetLinesAsync(200, 20, scrolledOn.Token);
        await scrolledOn.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => givenUp);
        var wanted = GetAsync(210, 20);
        CollectionAssert.AreEqual(new List<string> { "steps 4701 100" }, source.Calls);
        source.Answer("steps 4701 100");

        AssertLines(await wanted, 4790, 4771);
    }

    [TestMethod]
    public async Task PieceOfALiveRunIsReadAgainWhenItHasGrown()
    {
        source.Played = 150;
        var pieces = new StepPieces(first => source.ReadStepsAsync(first, 100, TestContext.CancellationToken));
        await pieces.ReadAsync(120, 150);
        Assert.AreEqual(150, pieces.Find(150)?.Number);
        Assert.IsNull(pieces.Find(151));

        source.Played = 180;
        await pieces.ReadAsync(140, 170);

        Assert.AreEqual(170, pieces.Find(170)?.Number);
        Assert.AreEqual(80, pieces.Count);
    }

    private Task<IReadOnlyList<JournalLine>> GetAsync(int start, int count) =>
        player.Journal.GetLinesAsync(start, count, TestContext.CancellationToken);

    private void AssertLines(IReadOnlyList<JournalLine> lines, int newest, int oldest)
    {
        CollectionAssert.AreEqual(
            Enumerable.Range(oldest, newest - oldest + 1).Reverse()
                .Select(number => new JournalLine(number, JournalTexts.GetLine(episode.Steps[number - 1], exit: null)))
                .ToList(),
            lines.ToList());
    }
}
