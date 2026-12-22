using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Application.Queries.CompareSeries;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Statistics.UnitTests;

[TestClass]
public sealed class CompareSeriesTests
{
    private static readonly GridObjectState Actor = new(GridObjectKind.Actor, 1, new Position(0, 0));
    private static readonly GridObjectState Exit = new(GridObjectKind.Exit, 2, new Position(2, 0));
    private static readonly GridObjectState Block = new(GridObjectKind.Block, 3, new Position(1, 1));
    private static readonly WorldState Map = new(3, 2, [Actor, Exit, Block]);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task FiguresAreCalculatedFromTheTotals()
    {
        // Won: 1 of 2 steps blocked on a path of 1, 0 of 10 on a path of 10, 3 of 5 without a path.
        var won = Totals(EpisodeOutcome.ExitReached, episodes: 3, steps: 17, blocked: 4) with
        {
            MedianSteps = 5,
            MinSteps = 2,
            MaxSteps = 10,
            Turns = 7,
            MedianTurns = 2,
            MinTurns = 1,
            MaxTurns = 4,
            EpisodesWithShortestPath = 2,
            PathRatios = 3,
        };
        var lost = Totals(EpisodeOutcome.TurnLimitReached, episodes: 1, steps: 23, blocked: 6);

        var figures = await GetFiguresAsync(Generated() with { Outcomes = [lost, won] });

        Assert.AreEqual(0.75, figures.SuccessRate);
        Assert.AreSequenceEqual([new LossCount(EpisodeOutcome.TurnLimitReached, 1)], figures.Losses);
        Assert.AreEqual(new ValueSpread(17 / 3.0, 5, 2, 10), figures.WonSteps);
        Assert.AreEqual(new ValueSpread(7 / 3.0, 2, 1, 4), figures.WonTurns);
        Assert.AreEqual(0.25, figures.BlockedStepShare);
        Assert.AreEqual(1.5, figures.PathRatio);
    }

    [TestMethod]
    public async Task WithoutResultsEveryFigureIsNullAndTheLossesAreZero()
    {
        var figures = await GetFiguresAsync(Generated());

        Assert.IsNull(figures.SuccessRate);
        Assert.AreSequenceEqual([new LossCount(EpisodeOutcome.TurnLimitReached, 0)], figures.Losses);
        Assert.IsNull(figures.WonSteps);
        Assert.IsNull(figures.WonTurns);
        Assert.IsNull(figures.BlockedStepShare);
        Assert.IsNull(figures.PathRatio);
    }

    [TestMethod]
    public async Task WithOnlyLostEpisodesTheRateIsZero()
    {
        var figures = await GetFiguresAsync(
            Generated() with { Outcomes = [Totals(EpisodeOutcome.TurnLimitReached, episodes: 2, steps: 8, blocked: 2)] });

        Assert.AreEqual(0.0, figures.SuccessRate);
        Assert.AreEqual(2, figures.Losses.Single().Episodes);
        Assert.IsNull(figures.WonSteps);
        Assert.IsNull(figures.WonTurns);
        Assert.AreEqual(0.25, figures.BlockedStepShare);
        Assert.IsNull(figures.PathRatio);
    }

    [TestMethod]
    public async Task WithoutAnyShortestPathOnlyThePathIsNull()
    {
        var won = Totals(EpisodeOutcome.ExitReached, episodes: 1, steps: 4, blocked: 0) with
        {
            EpisodesWithShortestPath = 0,
            PathRatios = 0,
        };

        var figures = await GetFiguresAsync(Generated() with { Outcomes = [won] });

        Assert.IsNull(figures.PathRatio);
        Assert.AreEqual(1.0, figures.SuccessRate);
        Assert.AreEqual(4.0, figures.WonSteps?.Average);
        Assert.AreEqual(0.0, figures.BlockedStepShare);
    }

    [TestMethod]
    public async Task SumsAtTheLimitsDoNotOverflow()
    {
        const int half = 500_000;
        const long steps = half * 100_000L;

        var figures = await GetFiguresAsync(Generated() with
        {
            Outcomes =
            [
                Totals(EpisodeOutcome.ExitReached, half, steps, blocked: steps / 2),
                Totals(EpisodeOutcome.TurnLimitReached, half, steps, blocked: 0),
            ],
        });

        Assert.AreEqual(0.5, figures.SuccessRate);
        Assert.AreEqual(100_000.0, figures.WonSteps?.Average);
        Assert.AreEqual(0.25, figures.BlockedStepShare);
    }

    [TestMethod]
    public async Task AnswerHasTheOrderOfTheRequest()
    {
        var comparison = await CompareAsync(Generated(id: 3), Generated(id: 1), Generated(id: 2));

        Assert.AreSequenceEqual([3L, 1L, 2L], comparison.Series.Select(figures => figures.Series.Id));
    }

    [TestMethod]
    public async Task UnknownSeriesIsAnError()
    {
        var handler = new CompareSeriesHandler(new SavedResults([Generated(id: 1)]));

        await Assert.ThrowsExactlyAsync<SeriesNotFoundException>(
            () => handler.ExecuteAsync([1, 2], TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task GeneratedMapsAreTheSameWithEqualSettingsAndSeeds()
    {
        var one = Generated();

        await AssertSameAsync(true, one, one);
        await AssertSameAsync(true, one, WithSettings(one, settings => settings with { ActorBrain = (BrainKind)99 }));
        await AssertSameAsync(true, one, one with
        {
            Progress = one.Progress with { Threads = 7, Recording = new RecordingSettings(), State = SeriesState.Stopped },
        });
        await AssertSameAsync(false, one, one with { Progress = one.Progress with { Seed = 6 } });
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { Episodes = 11 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { MaxTurns = 11 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { ActorSpeed = 1 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { Map = new MapSettings { Width = 11 } }));
    }

    [TestMethod]
    public async Task ReadyMapsAreTheSameWithEqualSizeAndObjects()
    {
        var one = Ready(Map);

        await AssertSameAsync(true, one, Ready(Map with { Objects = [Block, Exit, Actor] }));
        await AssertSameAsync(true, one, one with
        {
            Progress = one.Progress with
            {
                Seed = 6,
                ReadyMap = one.Progress.ReadyMap! with { From = new RecordingStep(12, 345, 40) },
            },
        });
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { MaxTurns = 11 }));
        await AssertSameAsync(false, one, Ready(Map with { Width = 4 }));
        await AssertSameAsync(false, one, Ready(Map with { Height = 3 }));
        await AssertSameAsync(false, one, Ready(Map with { Objects = [Actor, Exit] }));
        await AssertSameAsync(false, one, Ready(Map with { Objects = [Actor with { Id = 4 }, Exit, Block] }));
        await AssertSameAsync(false, one, Ready(Map with { Objects = [Actor, Exit, Block with { Position = new(0, 1) }] }));
        await AssertSameAsync(false, one, Ready(Map with { Objects = [Actor with { Id = 2 }, Exit with { Id = 1 }, Block] }));
        await AssertSameAsync(false, one, Generated());
    }

    [TestMethod]
    public async Task MissingReadyMapIsNotEqualToAnything()
    {
        var missing = Ready(Map) with { ReadyMap = null };

        await AssertSameAsync(false, missing, missing);
        await AssertSameAsync(false, missing, Ready(Map));
        await AssertSameAsync(false, missing, Generated());
        Assert.IsTrue((await CompareAsync(missing)).SameConditions);
    }

    [TestMethod]
    public async Task OneDifferentSeriesOfThreeIsEnough()
    {
        var other = Generated(id: 3);

        Assert.IsTrue((await CompareAsync(Generated(id: 1), Generated(id: 2), other)).SameConditions);
        other = other with { Progress = other.Progress with { Seed = 6 } };
        Assert.IsFalse((await CompareAsync(Generated(id: 1), Generated(id: 2), other)).SameConditions);
    }

    private static OutcomeTotals Totals(EpisodeOutcome outcome, int episodes, long steps, long blocked) => new()
    {
        Outcome = outcome,
        Episodes = episodes,
        Steps = steps,
        MedianSteps = 1,
        MinSteps = 1,
        MaxSteps = 1,
        Turns = episodes,
        MedianTurns = 1,
        MinTurns = 1,
        MaxTurns = 1,
        BlockedSteps = blocked,
        EpisodesWithShortestPath = episodes,
        PathRatios = episodes,
    };

    private static SeriesResults Generated(long id = 1) => new(
        new SeriesProgress
        {
            Id = id,
            State = SeriesState.Completed,
            Settings = new SeriesSettings { Episodes = 10 },
            ReadyMap = null,
            Recording = null,
            Recordings = 0,
            Seed = 5,
            Threads = 1,
            Won = 0,
            Lost = 0,
            Failed = 0,
            Done = 0,
            Left = 10,
            RunningSeconds = 0,
            EpisodesPerSecond = null,
            SecondsLeft = null,
            Created = DateTimeOffset.UnixEpoch,
            FirstStarted = null,
            Ended = null,
            FailureReason = null,
            LastErrorCode = null,
        },
        ReadyMap: null,
        Outcomes: []);

    private static SeriesResults Ready(WorldState map)
    {
        var generated = WithSettings(Generated(), settings => settings with { Map = null });
        return generated with
        {
            Progress = generated.Progress with
            {
                ReadyMap = new ReadyMapSource { Width = map.Width, Height = map.Height },
            },
            ReadyMap = map,
        };
    }

    private static SeriesResults WithSettings(SeriesResults results, Func<SeriesSettings, SeriesSettings> change) =>
        results with { Progress = results.Progress with { Settings = change(results.Progress.Settings) } };

    private async Task AssertSameAsync(bool expected, SeriesResults one, SeriesResults other)
    {
        one = one with { Progress = one.Progress with { Id = 1 } };
        other = other with { Progress = other.Progress with { Id = 2 } };
        Assert.AreEqual(expected, (await CompareAsync(one, other)).SameConditions);
        Assert.AreEqual(expected, (await CompareAsync(other, one)).SameConditions);
    }

    private async Task<SeriesFigures> GetFiguresAsync(SeriesResults results) =>
        (await CompareAsync(results)).Series.Single();

    private Task<SeriesComparison> CompareAsync(params SeriesResults[] series) =>
        new CompareSeriesHandler(new SavedResults(series)).ExecuteAsync(
            [.. series.Select(results => results.Progress.Id)], TestContext.CancellationToken);

    private sealed class SavedResults(SeriesResults[] series) : IGetSeriesResults
    {
        public Task<SeriesResults> ExecuteAsync(long seriesId, CancellationToken cancellationToken) =>
            Task.FromResult(series.SingleOrDefault(results => results.Progress.Id == seriesId)
                ?? throw new SeriesNotFoundException(seriesId));
    }
}
