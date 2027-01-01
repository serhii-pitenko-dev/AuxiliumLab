using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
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

    public void Dispose()
    {
        player.Dispose();
        SynchronizationContext.SetSynchronizationContext(null);
    }

    [TestMethod]
    public async Task NewestLineIsTheShownStep()
    {
        await player.OpenAsync();
        Assert.IsEmpty(await GetAsync(0, 10));

        await player.GoToAsync(4);

        Assert.AreEqual(4, (await player.Journal.GetLinesAsync(0, 10, TestContext.CancellationToken)).Total);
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

    /// <summary>
    /// Nothing refreshes the list afterwards, so a line without its text would stay so until the user scrolls.
    /// </summary>
    [TestMethod]
    public async Task StepsThatThePlayerDropsDuringTheReadHaveTheirLines()
    {
        await player.OpenAsync();
        while (player.Shown < 1580)
        {
            await player.StepForwardAsync();
        }

        source.Calls.Clear();
        source.HoldsBack = true;
        await player.StepForwardAsync();
        Assert.IsNotNull(player.Find(601));
        var lines = GetAsync(1581 - 610, 20);
        CollectionAssert.AreEqual(new List<string> { "steps 1601 100", "steps 501 100" }, source.Calls);

        source.Answer("steps 1601 100");
        Assert.IsNull(player.Find(610));
        source.Answer("steps 501 100");

        AssertLines(await lines, 610, 591);
        Assert.HasCount(2, source.Calls);
        Assert.IsLessThanOrEqualTo(StepPieces.PieceSize * StepPieces.MaxPieces, player.Journal.KeptSteps);
    }

    [TestMethod]
    public async Task PieceThatIsDroppedDuringTheReadOfAnotherOneHasItsLines()
    {
        await player.OpenAsync();
        await player.GoToAsync(5000);
        for (var newest = 1000; newest > 0; newest -= 100)
        {
            await GetAsync(5000 - newest, 40);
        }

        source.HoldsBack = true;
        var lines = GetAsync(5000 - 4710, 20);
        source.Answer("steps 4701 100");
        var others = GetAsync(5000 - 40, 20);
        source.Answer("steps 1 100", "steps 4601 100");

        AssertLines(await lines, 4710, 4691);
        AssertLines(await others, 40, 21);
        Assert.IsLessThanOrEqualTo(StepPieces.PieceSize * StepPieces.MaxPieces, player.Journal.KeptSteps);
    }

    /// <summary>The episode is gone. The user has just read a part of these lines.</summary>
    [TestMethod]
    public async Task LinesThatTheBrowserHasKeepTheirTextAfterARefusedRead()
    {
        await player.OpenAsync();
        await player.GoToAsync(5000);
        AssertLines(await GetAsync(5000 - 4850, 20), 4850, 4831);
        source.StepsRefusal = new ApiException(ErrorCodes.RecordingNotFound, 404);

        var lines = await GetAsync(5000 - 4810, 20);

        AssertLines([.. lines.Take(10)], 4810, 4801);
        Assert.AreSequenceEqual(
            Enumerable.Range(4791, 10).Reverse().Select(number => new JournalLine(number, $"Step {number}: not available")),
            lines.Skip(10));
        Assert.AreEqual(ErrorCodes.RecordingNotFound, player.Failure?.Code);

        // The player has the first steps, the journal nothing of the others.
        lines = await GetAsync(20, 20);
        AssertLines([.. lines.Take(11)], 4980, 4970);
        Assert.EndsWith("not available", lines[11].Text);
    }

    /// <summary>A read that is already running can be too old for the steps that Host has played meanwhile.</summary>
    [TestMethod]
    public void StepsPlayedAfterTheBeginOfARunningReadHaveTheirLines()
    {
        var thread = new BrowserThread();
        SynchronizationContext.SetSynchronizationContext(thread);
        source.Played = 1250;
        source.End = null;
        using var live = new EpisodePlayer(
            source, new EpisodeProgress(1250, End: null), new FakeTimeProvider(), exception => throw exception);
        _ = live.OpenAsync();
        _ = live.GoToAsync(1250);
        thread.RunPosted();
        source.HoldsBack = true;
        using var jumped = new CancellationTokenSource();
        _ = live.Journal.GetLinesAsync(31, 15, jumped.Token);
        Assert.AreEqual("steps 1201 100", source.Calls[^1]);

        live.Report(new EpisodeProgress(1290, End: null));
        source.Played = 1290;
        _ = live.GoToAsync(1290);
        source.Answer("map 1290", "steps 1260 100");
        jumped.Cancel();
        thread.RunPosted();
        Assert.AreEqual(1290, live.Shown);
        source.Calls.Clear();
        var first = live.Journal.GetLinesAsync(31, 9, TestContext.CancellationToken);
        var second = live.Journal.GetLinesAsync(31, 9, TestContext.CancellationToken);
        Assert.IsEmpty(source.Calls);

        // The answer is as old as its question.
        source.Played = 1250;
        source.Answer("steps 1201 100");
        thread.RunPosted();
        source.Played = 1290;
        CollectionAssert.AreEqual(new List<string> { "steps 1201 100" }, source.Calls);
        source.Answer("steps 1201 100");
        thread.RunPosted();

        Assert.IsTrue(first.IsCompletedSuccessfully);
        Assert.IsTrue(second.IsCompletedSuccessfully);
        AssertLines(first.Result.Lines, 1259, 1251);
        AssertLines(second.Result.Lines, 1259, 1251);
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

    private async Task<IReadOnlyList<JournalLine>> GetAsync(int start, int count) =>
        (await player.Journal.GetLinesAsync(start, count, TestContext.CancellationToken)).Lines;

    private void AssertLines(IReadOnlyList<JournalLine> lines, int newest, int oldest)
    {
        CollectionAssert.AreEqual(
            Enumerable.Range(oldest, newest - oldest + 1).Reverse()
                .Select(number => new JournalLine(number, JournalTexts.GetLine(episode.Steps[number - 1], exit: null)))
                .ToList(),
            lines.ToList());
    }
}
