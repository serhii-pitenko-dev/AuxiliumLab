using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Application.Queries.CompareSeries;
using AiSandBox.Statistics.Contracts;
using static AiSandBox.Statistics.UnitTests.TestResults;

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
        Assert.AreSequenceEqual(
            [new LossCount(EpisodeOutcome.TurnLimitReached, 1), new LossCount(EpisodeOutcome.Caught, 0)], figures.Losses);
        Assert.AreEqual(new ValueSpread(17 / 3.0, 5, 2, 10), figures.WonSteps);
        Assert.AreEqual(new ValueSpread(7 / 3.0, 2, 1, 4), figures.WonTurns);
        Assert.AreEqual(0.25, figures.BlockedSteps.Value);
        Assert.AreEqual(1.5, figures.PathRatio);
    }

    [TestMethod]
    public async Task WithoutResultsEveryFigureIsNullAndTheLossesAreZero()
    {
        var figures = await GetFiguresAsync(Generated());

        Assert.IsNull(figures.SuccessRate);
        Assert.AreSequenceEqual(
            [new LossCount(EpisodeOutcome.TurnLimitReached, 0), new LossCount(EpisodeOutcome.Caught, 0)], figures.Losses);
        Assert.IsNull(figures.WonSteps);
        Assert.IsNull(figures.WonTurns);
        Assert.IsNull(figures.BlockedSteps.Value);
        Assert.IsNull(figures.PathRatio);
    }

    [TestMethod]
    public async Task WithOnlyLostEpisodesTheRateIsZero()
    {
        var figures = await GetFiguresAsync(
            Generated() with { Outcomes = [Totals(EpisodeOutcome.TurnLimitReached, episodes: 2, steps: 8, blocked: 2)] });

        Assert.AreEqual(0.0, figures.SuccessRate);
        Assert.AreEqual(2, figures.Losses.Single(loss => loss.Outcome == EpisodeOutcome.TurnLimitReached).Episodes);
        Assert.IsNull(figures.WonSteps);
        Assert.IsNull(figures.WonTurns);
        Assert.AreEqual(0.25, figures.BlockedSteps.Value);
        Assert.IsNull(figures.PathRatio);
    }

    /// <summary>
    /// Spec 0021, AC-23: a resumed series has episodes with and without the new numbers. Only the counted ones are below the line.
    /// </summary>
    [TestMethod]
    public async Task CollisionsAreOnlyThoseOfTheCountedEpisodes()
    {
        var caught = Totals(EpisodeOutcome.Caught, episodes: 4, steps: 40, blocked: 10) with
        {
            EpisodesWithCollisions = 2, WalkedIntoEnemy = 1, EnemySteps = 3, EnemyStepsBlockedByEnemy = 1,
        };
        var won = Totals(EpisodeOutcome.ExitReached, episodes: 3, steps: 40, blocked: 0) with
        {
            EpisodesWithCollisions = 1, EnemySteps = 1,
        };

        var figures = await GetFiguresAsync(Generated() with { Outcomes = [won, caught] });

        Assert.AreEqual(new CountedShare(10, 80), figures.BlockedSteps);
        Assert.AreEqual(3, figures.EpisodesWithCollisions);
        Assert.AreEqual((0.5, 0.25), (figures.WalkedIntoEnemy?.Value, figures.EnemiesInEachOthersWay?.Value));

        figures = await GetFiguresAsync(Generated() with
        {
            Outcomes = [won, caught with { EpisodesWithCollisions = 0, WalkedIntoEnemy = 0 }],
        });
        Assert.AreEqual(new CountedShare(0, 0), figures.WalkedIntoEnemy);
        Assert.IsNull(figures.WalkedIntoEnemy?.Value);

        figures = await GetFiguresAsync(Generated() with
        {
            Outcomes = [Totals(EpisodeOutcome.Caught, episodes: 4, steps: 40, blocked: 10) with { EpisodesWithCollisions = 0 }],
        });
        Assert.AreEqual(0.25, figures.BlockedSteps.Value);
        Assert.IsNull(figures.WalkedIntoEnemy);
        Assert.IsNull(figures.EnemiesInEachOthersWay);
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
        Assert.AreEqual(0.0, figures.BlockedSteps.Value);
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
        Assert.AreEqual(0.25, figures.BlockedSteps.Value);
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
        await AssertSameAsync(true, one, WithSettings(one, settings => settings with { ActorBrain = BrainKind.GoRight }));
        await AssertSameAsync(true, one, one with
        {
            Progress = one.Progress with { Threads = 7, Recording = new RecordingSettings(), State = SeriesState.Stopped },
        });
        await AssertSameAsync(false, one, one with { Progress = one.Progress with { Seed = 6 } });
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { Episodes = 11 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { MaxTurns = 11 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { ActorSpeed = 1 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { VisionRadius = 7 }));
        await AssertSameAsync(
            true,
            WithSettings(one, settings => settings with { VisionRadius = 7 }),
            WithSettings(one, settings => settings with { VisionRadius = 7 }));
        await AssertSameAsync(false, one, WithSettings(one, settings => settings with { Map = new MapSettings { Width = 11 } }));
    }

    /// <summary>Spec 0021, requirement 27: the number counts, not how it was set.</summary>
    [TestMethod]
    public async Task WayToSetTheEnemiesIsNotACondition()
    {
        var bySide = With(new EnemyAmount(EnemyWay.Per10x10BySide, 3), 9);

        await AssertSameAsync(true, bySide, With(EnemyAmount.Fixed(9), 9));
        await AssertSameAsync(false, bySide, With(new EnemyAmount(EnemyWay.Per10x10BySide, 3), 8));

        // Nine in two ways, but another seed, distance or size.
        var other = With(EnemyAmount.Fixed(9), 9);
        await AssertSameAsync(false, bySide, other with { Progress = other.Progress with { Seed = other.Progress.Seed + 1 } });
        await AssertSameAsync(false, bySide, WithSettings(other, settings => settings with { Map = settings.Map! with { EnemyDistance = 7 } }));
        await AssertSameAsync(false, bySide, WithSettings(other, settings => settings with { Map = settings.Map! with { Width = 30 } }));

        static SeriesResults With(EnemyAmount amount, int count) => WithSettings(
            Generated(), settings => settings with { EnemyAmount = amount, Map = settings.Map! with { EnemyCount = count } });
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

    /// <summary>The order of the objects does not matter. A map that cannot be read is alone, a generated one in no group.</summary>
    [TestMethod]
    public async Task EveryReadyMapIsInOneGroup()
    {
        var comparison = await CompareAsync(
            WithId(Ready(Map), 6),
            WithId(Generated(), 5),
            WithId(Ready(Map with { Objects = [Actor, Exit] }), 4),
            WithId(Ready(Map) with { ReadyMap = null }, 3),
            WithId(WithSettings(Ready(Map with { Objects = [Block, Exit, Actor] }), settings => settings with { MaxTurns = 11 }), 2),
            WithId(Ready(Map) with { ReadyMap = null }, 1));

        Assert.AreEqual("6 2|4|3|1", string.Join('|', comparison.ReadyMapGroups.Select(group => string.Join(' ', group))));
        Assert.IsFalse(comparison.SameConditions);
        Assert.IsEmpty((await CompareAsync(Generated(id: 1), Generated(id: 2))).ReadyMapGroups);

        static SeriesResults WithId(SeriesResults results, long id) =>
            results with { Progress = results.Progress with { Id = id } };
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

    /// <summary>The model belongs to the brain, and only the brain may differ.</summary>
    [TestMethod]
    public async Task ModelIsNotACondition()
    {
        var model = WithSettings(
            Generated(), settings => settings with { ActorBrain = BrainKind.TrainedModel, ModelId = 1 });

        await AssertSameAsync(true, model, Generated());
        await AssertSameAsync(true, model, WithSettings(model, settings => settings with { ModelId = 2 }));
        await AssertSameAsync(false, model, WithSettings(model, settings => settings with { ModelId = 2, VisionRadius = 3 }));
    }

    /// <summary>In every order: over all series together either the heroes or the enemies must be the same.</summary>
    [TestMethod]
    public async Task OnlyTheBrainsOfOneSideMayDiffer()
    {
        var random = WithBrains(BrainKind.Random, BrainKind.Random);
        var goRight = WithBrains(BrainKind.GoRight, BrainKind.Random);
        var chaser = WithBrains(BrainKind.Random, BrainKind.Chaser);
        var model = WithBrains(BrainKind.TrainedModel, BrainKind.Random, modelId: 1);

        await AssertSameAsync(true, random, goRight);
        await AssertSameAsync(true, random, chaser);
        await AssertSameAsync(false, goRight, chaser);
        await AssertSameAsync(true, model, WithBrains(BrainKind.TrainedModel, BrainKind.Random, modelId: 2));
        await AssertSameAsync(true, model, WithBrains(BrainKind.TrainedModel, BrainKind.Chaser, modelId: 1));
        await AssertSameAsync(false, model, WithBrains(BrainKind.TrainedModel, BrainKind.Chaser, modelId: 2));
        await AssertSameAsync(false, random, WithSettings(
            random, settings => settings with { Enemies = settings.Enemies with { Speed = 3 } }));

        // Every pair with the first one is fair, all three are not.
        SeriesResults[] three = [Numbered(random, 1), Numbered(goRight, 2), Numbered(chaser, 3)];
        int[][] orders = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];
        foreach (var order in orders)
        {
            Assert.IsFalse((await CompareAsync([.. order.Select(index => three[index])])).SameConditions);
        }

        static SeriesResults Numbered(SeriesResults results, long id) =>
            results with { Progress = results.Progress with { Id = id } };
    }

    [TestMethod]
    public async Task EverySettingOfTheEnemiesIsACondition()
    {
        var series = WithSettings(
            Generated(), settings => settings with { Map = settings.Map! with { EnemyCount = 2, EnemyDistance = 4 } });

        await AssertSameAsync(true, series, series);
        Func<SeriesSettings, SeriesSettings>[] changes =
        [
            settings => settings with { Map = settings.Map! with { EnemyCount = 3 } },
            settings => settings with { Map = settings.Map! with { EnemyDistance = 5 } },
            settings => settings with { Enemies = settings.Enemies with { Speed = 3 } },
            settings => settings with { Enemies = settings.Enemies with { VisionRadius = 6 } },
        ];
        foreach (var change in changes)
        {
            await AssertSameAsync(false, series, WithSettings(series, change));
        }
    }

    /// <summary>The model of the enemies is a part of their brain, as that of the hero.</summary>
    [TestMethod]
    public async Task EnemiesWithAnotherModelAreAnotherBrain()
    {
        var first = WithEnemyModel(BrainKind.Random, 1);

        await AssertSameAsync(true, first, WithEnemyModel(BrainKind.Random, 2));
        await AssertSameAsync(true, first, WithEnemyModel(BrainKind.GoRight, 1));
        await AssertSameAsync(false, first, WithEnemyModel(BrainKind.GoRight, 2));
        await AssertSameAsync(true, first, WithBrains(BrainKind.Random, BrainKind.Chaser));
        await AssertSameAsync(false, first, WithBrains(BrainKind.GoRight, BrainKind.Chaser));

        static SeriesResults WithEnemyModel(BrainKind hero, long modelId) => WithSettings(
            WithBrains(hero, BrainKind.TrainedModel),
            settings => settings with { Enemies = settings.Enemies with { ModelId = modelId } });
    }

    /// <summary>A series keeps the id of its deleted model. The names can be equal.</summary>
    [TestMethod]
    public async Task DeletedModelsAreToldApartByTheirIds()
    {
        await AssertSameAsync(true, Deleted(1, BrainKind.Random), Deleted(1, BrainKind.Chaser));
        await AssertSameAsync(true, Deleted(1, BrainKind.Random), Deleted(2, BrainKind.Random));
        await AssertSameAsync(false, Deleted(1, BrainKind.Random), Deleted(2, BrainKind.Chaser));

        static SeriesResults Deleted(long modelId, BrainKind enemies)
        {
            var results = WithBrains(BrainKind.TrainedModel, enemies, modelId);
            return results with { Progress = results.Progress with { Model = new UsedModel("Mine", IsDeleted: true) } };
        }
    }

    [TestMethod]
    public async Task CaughtIsAWayToLose()
    {
        var figures = await GetFiguresAsync(Generated() with
        {
            Outcomes =
            [
                Totals(EpisodeOutcome.Caught, episodes: 3, steps: 6, blocked: 0),
                Totals(EpisodeOutcome.ExitReached, episodes: 1, steps: 2, blocked: 0),
            ],
        });

        Assert.AreEqual(0.25, figures.SuccessRate);
        Assert.AreSequenceEqual(
            [new LossCount(EpisodeOutcome.TurnLimitReached, 0), new LossCount(EpisodeOutcome.Caught, 3)], figures.Losses);
        Assert.AreEqual(2.0, figures.WonSteps?.Average);
    }

    [TestMethod]
    public async Task OneDifferentSeriesOfThreeIsEnough()
    {
        var other = Generated(id: 3);

        Assert.IsTrue((await CompareAsync(Generated(id: 1), Generated(id: 2), other)).SameConditions);
        other = other with { Progress = other.Progress with { Seed = 6 } };
        Assert.IsFalse((await CompareAsync(Generated(id: 1), Generated(id: 2), other)).SameConditions);
    }

    private static SeriesResults Ready(WorldState map)
    {
        var generated = WithSettings(Generated(), settings => settings with { Map = null });
        return generated with
        {
            Progress = generated.Progress with
            {
                ReadyMap = new ReadyMapSource { Width = map.Width, Height = map.Height, EnemyCount = 0 },
            },
            ReadyMap = map,
        };
    }

    private static SeriesResults WithBrains(BrainKind hero, BrainKind enemies, long? modelId = null) => WithSettings(
        Generated(),
        settings => settings with
        {
            ActorBrain = hero, ModelId = modelId, Enemies = settings.Enemies with { Brain = enemies },
        });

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
