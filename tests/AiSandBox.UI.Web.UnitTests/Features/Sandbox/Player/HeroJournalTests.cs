using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Spec 0014, requirement 26: the filter <i>Only the hero</i> of the journal.</summary>
[TestClass]
public sealed class HeroJournalTests : IDisposable
{
    private const int Length = 20_000;

    private readonly TestEpisode episode = new(Length, enemies: 4);
    private readonly FakeEpisodeSource source;
    private readonly EpisodePlayer player;

    public HeroJournalTests()
    {
        source = new FakeEpisodeSource(episode);
        player = new EpisodePlayer(
            source, new EpisodeProgress(Length, new EpisodeEnd(9)), new FakeTimeProvider(), exception => throw exception);
    }

    public required TestContext TestContext { get; init; }

    public void Dispose() => player.Dispose();

    [TestMethod]
    public async Task StepsNearTheBeginningNeedNoRead()
    {
        await player.OpenAsync();
        Assert.IsEmpty((await GetAsync(0, 10)).Lines);

        for (var step = 1; step <= 90; step++)
        {
            await player.StepForwardAsync();
            await AssertLinesAsync(0, 200);
        }

        for (var step = 89; step >= 0; step--)
        {
            await player.StepBackAsync();
            await AssertLinesAsync(0, 200);
        }

        Assert.IsFalse(source.Calls.Any(call => call.StartsWith("hero", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task AfterAJumpTheStepsAreReadBackFromTheShownOne()
    {
        await player.OpenAsync();
        await player.GoToAsync(15_000);
        await GetAsync(0, 40);
        Assert.AreEqual("hero steps before 15001 100", source.Calls[^1]);
        var calls = source.Calls.Count;

        await AssertLinesAsync(0, 40);
        await AssertLinesAsync(30, 40);
        Assert.HasCount(calls, source.Calls);

        // Back and forward over the edges of what is known.
        foreach (var step in new[] { 14_999, 14_998, 15_002, 14_000, 13_990, 14_020, 3, 0, Length, 1 })
        {
            await player.GoToAsync(step);
            await AssertLinesAsync(0, 40);
            await AssertLinesAsync(7, 5);
        }
    }

    /// <summary>The number of the lines is known only at the beginning of the episode. Until then there is always one more.</summary>
    [TestMethod]
    public async Task WholeEpisodeCanBeScrolledThroughAndBackWithAThousandKeptSteps()
    {
        await player.OpenAsync();
        await player.GoToAsync(Length);
        var expected = GetExpected(Length);
        var start = 0;
        int total;
        do
        {
            total = await AssertLinesAsync(start, 40);
            Assert.IsGreaterThanOrEqualTo(Math.Min(expected.Count, start + 40), total);
            Assert.IsLessThanOrEqualTo(HeroSteps.PieceSize * HeroSteps.MaxPieces, player.Journal.KeptSteps);
            start += 35;
        }
        while (start < total);

        Assert.AreEqual(expected.Count, total);
        for (start = expected.Count - 40; start >= 0; start -= 333)
        {
            await AssertLinesAsync(start, 40);
            Assert.IsLessThanOrEqualTo(HeroSteps.PieceSize * HeroSteps.MaxPieces, player.Journal.KeptSteps);
        }

        await AssertLinesAsync(0, 40);
    }

    [TestMethod]
    public async Task WhilePlayingOnTheNewStepsComeFromThePlayer()
    {
        await player.OpenAsync();
        await player.GoToAsync(10_000);
        await AssertLinesAsync(0, 40);
        var calls = source.Calls.Count(call => call.StartsWith("hero", StringComparison.Ordinal));

        for (var step = 10_001; step <= 11_500; step++)
        {
            await player.StepForwardAsync();
            if (step % 7 == 0)
            {
                await AssertLinesAsync(0, 40);
            }
        }

        Assert.AreEqual(calls, source.Calls.Count(call => call.StartsWith("hero", StringComparison.Ordinal)));
        await AssertLinesAsync(100, 300);
    }

    [TestMethod]
    public async Task WaitThatIsGivenUpDoesNotDisturbTheNextOne()
    {
        await player.OpenAsync();
        await player.GoToAsync(9_000);
        source.HoldsBack = true;
        using var scrolledOn = new CancellationTokenSource();

        var givenUp = player.Journal.GetHeroLinesAsync(0, 20, scrolledOn.Token);
        await scrolledOn.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => givenUp);
        var wanted = GetAsync(5, 20);
        source.HoldsBack = false;
        source.Answer("hero steps before 9001 100");

        AssertAreEqual(GetExpected(9_000).Skip(5).Take(20), (await wanted).Lines);
        Assert.AreEqual(1, source.Calls.Count(call => call == "hero steps before 9001 100"));
    }

    [TestMethod]
    public async Task RefusedReadLeavesTheLinesThatAreHere()
    {
        await player.OpenAsync();
        await player.GoToAsync(9_000);
        await AssertLinesAsync(0, 100);
        source.StepsRefusal = new ApiException(ErrorCodes.RecordingNotFound, 404);

        var page = await GetAsync(90, 20);

        AssertAreEqual(GetExpected(9_000).Skip(90).Take(10), page.Lines);
        Assert.AreEqual(100, page.Total);
        Assert.AreEqual(ErrorCodes.RecordingNotFound, player.Failure?.Code);
    }

    private Task<JournalPage> GetAsync(int start, int count) =>
        player.Journal.GetHeroLinesAsync(start, count, TestContext.CancellationToken);

    /// <returns>The total.</returns>
    private async Task<int> AssertLinesAsync(int start, int count)
    {
        var page = await GetAsync(start, count);
        AssertAreEqual(GetExpected(player.Shown).Skip(start).Take(count), page.Lines);
        return page.Total;
    }

    private List<int> GetExpected(int shown) =>
        [.. episode.Steps.Take(shown).Where(step => step.Actor == 1).Select(step => step.Number).Reverse()];

    private static void AssertAreEqual(IEnumerable<int> expected, IReadOnlyList<JournalLine> lines)
    {
        Assert.AreSequenceEqual(expected, lines.Select(line => line.Step));
        Assert.IsTrue(lines.All(line => line.Text.Contains("· Hero: ", StringComparison.Ordinal)));
    }
}
