using System.Numerics;
using System.Text.Json;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The four ways to set the enemies in everything that plays (spec 0021, AC-27 to AC-31).</summary>
[TestClass]
public sealed class EnemyWaysTests
{
    private const long Seed = 77;

    /// <summary>
    /// Every size against a calculation of its own: for 0.01 and 50, and for the first value at every half and the one before it,
    /// as long as there are at most 52 enemies.
    /// </summary>
    [TestMethod]
    [DataRow(EnemyWay.PercentOfCells)]
    [DataRow(EnemyWay.Per10x10ByArea)]
    [DataRow(EnemyWay.Per10x10BySide)]
    public void NumberIsThatOfAnIndependentCalculation(EnemyWay way)
    {
        var halves = 0;
        for (var width = 2; width <= 150; width++)
        {
            for (var height = 1; height <= 100; height++)
            {
                BigInteger cells = width * height;
                Check(1, width, height, cells);
                Check(5000, width, height, cells);
                for (var number = 0; number <= 51; number++)
                {
                    // The smallest value in hundredths whose exact number is at least this number and a half.
                    var first = way == EnemyWay.Per10x10BySide
                        ? Root((BigInteger.Pow((1000 * number) + 500, 2) + cells - 1) / cells - 1) + 1
                        : ((10_000 * number) + 5000 + cells - 1) / cells;
                    if (first > 5000)
                    {
                        break;
                    }

                    halves++;

                    // Above 10,000 cells one hundredth can be more than one enemy.
                    Assert.IsGreaterThanOrEqualTo(number + 1, Check(first, width, height, cells), $"{way} {first} on {width}x{height}");
                    if (first > 1)
                    {
                        Assert.IsLessThanOrEqualTo(
                            Math.Max(1, number), Check(first - 1, width, height, cells), $"{way} {first} - 1 on {width}x{height}");
                    }
                }
            }
        }

        Assert.IsGreaterThan(100_000, halves);

        int Check(BigInteger hundredths, int width, int height, BigInteger cells)
        {
            // Twice the exact number, rounded down; one more and halved is the number with a half rounded up.
            var twice = way == EnemyWay.Per10x10BySide
                ? Root(hundredths * hundredths * cells / 250_000)
                : 2 * hundredths * cells / 10_000;
            var expected = (int)BigInteger.Max(1, (twice + 1) / 2);
            var actual = new EnemyAmount(way, (decimal)hundredths / 100).GetCount(width, height);
            if (actual != expected)
            {
                Assert.Fail($"{way} {hundredths} hundredths on {width}x{height}: {actual}, but must be {expected}.");
            }

            return actual;
        }
    }

    /// <summary>AC-28: exactly 50 is accepted by a run, a series, a preset and a stage, the next value by none of them.</summary>
    [TestMethod]
    [DataRow(EnemyWay.FixedNumber, "50", "51", "Enemies.Count")]
    [DataRow(EnemyWay.PercentOfCells, "2.01", "2.02", "Enemies.Value")]
    [DataRow(EnemyWay.Per10x10ByArea, "2.01", "2.02", "Enemies.Value")]
    [DataRow(EnemyWay.Per10x10BySide, "10.09", "10.1", "Enemies.Value")]
    public async Task FiftyEnemiesAreAcceptedAndMoreAreRefusedEverywhere(EnemyWay way, string largest, string next, string setting)
    {
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        host.Brain.Holds = _ => true;
        var map = new MapSettings { Width = 50, Height = 50 };
        var possible = Amount(way, largest);

        var run = await host.StartLiveRunAsync(Run(possible), Seed);
        var series = await host.StartAsync(Series(possible));
        var preset = await host.SavePresetForAnswerAsync("largest", Preset(possible));
        Training(possible);

        Assert.AreEqual((possible, 50), Get(host.GetLiveRun(run).Settings.EnemyAmount, host.GetLiveRun(run).Settings.Map));
        var saved = (await host.GetAsync(series)).Settings;
        Assert.AreEqual((possible, 50), Get(saved.EnemyAmount, saved.Map!));
        Assert.AreEqual((possible, 50), Get(preset.Settings.EnemyAmount, preset.Settings.Map));

        var tooMany = Amount(way, next);
        await AssertRefusedAsync(() => host.StartLiveRunAsync(Run(tooMany), Seed));
        await AssertRefusedAsync(() => host.StartAsync(Series(tooMany)));
        await AssertRefusedAsync(() => host.SavePresetAsync("more", Preset(tooMany)));
        await AssertRefusedAsync(() => Task.FromResult(Training(tooMany)));
        Assert.AreEqual(run, host.GetCurrentLiveRun()!.Id);
        Assert.AreEqual(1, (await host.ListAsync(new SeriesFilter())).Total);
        Assert.HasCount(2, await host.ListPresetsAsync());
        host.Brain.Holds = _ => false;
        await host.CancelLiveRunAsync(run);

        LiveRunSettings Run(EnemyAmount amount) => new() { Map = map, EnemyAmount = amount, MaxTurns = 5 };

        StartSeriesCommand Series(EnemyAmount amount) => new(
            new SeriesSettings { Episodes = 1, Map = map, EnemyAmount = amount, MaxTurns = 5 }, Seed, Threads: null);

        PresetSettings Preset(EnemyAmount amount) => new() { Map = map, EnemyAmount = amount };

        static Training Training(EnemyAmount amount) => Create(
            TrainingDefaults.Get(LearningMode.Enemies, amount), [new(20, 20, 100, 10, true), new(50, 50, 100, 10, true)]);

        static (EnemyAmount?, int) Get(EnemyAmount? amount, MapSettings map) => (amount, map.EnemyCount);

        async Task AssertRefusedAsync(Func<Task> start)
        {
            var refused = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(start);
            Assert.AreEqual(setting, refused.Setting);
            if (way != EnemyWay.FixedNumber)
            {
                Assert.Contains($"The largest value there is {largest}.", refused.Message);
            }
        }
    }

    /// <summary>AC-29: on 20x20 every one of them gives 12 enemies. "Before" there was only the number of the map.</summary>
    [TestMethod]
    [DataRow(EnemyWay.FixedNumber, "12")]
    [DataRow(EnemyWay.PercentOfCells, "3")]
    [DataRow(EnemyWay.Per10x10ByArea, "3")]
    [DataRow(EnemyWay.Per10x10BySide, "6")]
    public async Task MapAndEpisodeAreThoseOfTheNumber(EnemyWay way, string value)
    {
        await using var host = new SeriesTestHost();
        var map = new MapSettings { Width = 20, Height = 20 };
        var before = await PlayAsync(new LiveRunSettings { Map = map with { EnemyCount = 12 }, MaxTurns = 20 });

        var now = await PlayAsync(new LiveRunSettings { Map = map, EnemyAmount = Amount(way, value), MaxTurns = 20 });

        Assert.AreEqual(before, now);
        Assert.AreNotEqual(
            before, await PlayAsync(new LiveRunSettings { Map = map, EnemyAmount = EnemyAmount.Fixed(11), MaxTurns = 20 }));

        async Task<string> PlayAsync(LiveRunSettings settings)
        {
            host.Brain.Plays = (_, step) => (ActorAction)(1 + (step * 7 % 9));
            var id = await host.StartLiveRunAsync(settings, Seed);
            Assert.AreEqual(LiveRunState.Completed, (await host.UntilLiveRunEndedAsync(id)).State);
            var steps = host.GetLiveRunSteps(id);
            return JsonSerializer.Serialize(new object[] { host.GetLiveRunState(id, 0), steps.Total, steps.Items });
        }
    }

    /// <summary>AC-30: without blocks there is room for all. The first stage has none, but the input of a training with enemies.</summary>
    [TestMethod]
    [DataRow(EnemyWay.FixedNumber, 3, 3, 3)]
    [DataRow(EnemyWay.PercentOfCells, 3, 12, 27)]
    [DataRow(EnemyWay.Per10x10ByArea, 3, 12, 27)]
    [DataRow(EnemyWay.Per10x10BySide, 3, 6, 9)]
    public async Task EveryStageOfARunningTrainingHasItsNumber(EnemyWay way, int small, int middle, int large)
    {
        var enemies = new CountingBrain();
        await using var host = new SeriesTestHost(decisions: enemies);
        await host.StartReadyWorkerAsync();

        // The hero reaches some exits on the small map: after two missed stages in a row the last one would not be played.
        var settings = TrainingDefaults.Get(LearningMode.Hero, new EnemyAmount(way, 3)) with
        {
            BlockSharePercent = 0, VisionRadius = 10, ThresholdPercent = 1,
        };

        var id = await host.StartTrainingAsync(new StartTrainingCommand(
            settings,
            Seed,
            [new(40, 10, 100, 2), new(10, 10, 100, 20, true), new(20, 20, 100, 2, true), new(30, 30, 100, 2, true)]));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var progress = await host.GetTrainingAsync(id);
        Assert.IsTrue(progress.Stages.All(stage => stage.Episodes >= 100), string.Join("; ", progress.Stages));
        Assert.AreSequenceEqual([(10, small), (20, middle), (30, large)], enemies.Seen.Distinct().Order());
        var session = host.Trainer.Sessions.Single();
        Assert.AreEqual(ModelInputVersion.WithEnemies, session.Request.InputVersion);
        Assert.HasCount(4, session.Stages);
    }

    /// <summary>AC-31: 2 + 49 x 2 are 100 steps in a turn, in every way.</summary>
    [TestMethod]
    [DataRow(EnemyWay.FixedNumber, "49")]
    [DataRow(EnemyWay.PercentOfCells, "49")]
    [DataRow(EnemyWay.Per10x10ByArea, "49")]
    [DataRow(EnemyWay.Per10x10BySide, "49")]
    public void ThousandTurnsAreAcceptedAndOneMoreIsNot(EnemyWay way, string value)
    {
        var settings = WithSpeeds(TrainingDefaults.Get(LearningMode.Hero, Amount(way, value)), 2, 2);

        // With a larger one the map has no room for 49.
        settings = settings with { Enemies = settings.Enemies with { Distance = 1 } };

        Create(settings, [new(10, 10, 100, 1000, true)]);

        Assert.AreEqual(
            "Stages[0].MaxTurns",
            Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(settings, [new(10, 10, 100, 1001, true)])).Setting);
    }

    /// <summary>AC-31: the proposal, a start without stages and a stage without turns agree and keep both limits.</summary>
    [TestMethod]
    [DataRow(LearningMode.Hero)]
    [DataRow(LearningMode.Enemies)]
    [DataRow(LearningMode.BothInTurns)]
    [DataRow(LearningMode.BothAtOnce)]
    public void DefaultTurnsKeepBothLimitsInEveryStage(LearningMode learns)
    {
        var lowered = 0;
        foreach (var (way, value) in new[]
        {
            (EnemyWay.FixedNumber, 50m), (EnemyWay.PercentOfCells, 0.33m), (EnemyWay.Per10x10ByArea, 0.33m), (EnemyWay.Per10x10BySide, 4m),
        })
        {
            foreach (var (hero, enemy) in new[] { (1, 1), (2, 2), (3, 2), (10, 1), (1, 10), (10, 10) })
            {
                var settings = WithSpeeds(TrainingDefaults.Get(learns, new EnemyAmount(way, value)), hero, enemy);
                var started = Create(settings, null).Stages.Select(stage => stage.Settings).ToArray();

                Assert.AreSequenceEqual(ProposedStages.Create(20, 20, settings), Create(settings, [.. ProposedStages.Create(20, 20, settings)])
                    .Stages.Select(stage => stage.Settings));
                foreach (var stage in ProposedStages.Create(150, 100, settings).Concat(started))
                {
                    var turns = ProposedStages.GetDefaultTurns(stage.Width, stage.Height, settings, stage.WithEnemies, stage.EnemyCount);
                    Assert.AreEqual(turns, stage.MaxTurns);
                    var count = stage.WithEnemies ? settings.Enemies.Amount.GetCount(stage.Width, stage.Height) : 0;
                    var ofAll = hero + (count * enemy);
                    var ofOne = learns switch { LearningMode.Hero => hero, LearningMode.Enemies => enemy, _ => Math.Max(hero, enemy) };
                    var wanted = 20 * Math.Max(stage.Width, stage.Height);
                    Assert.AreEqual(Math.Min(wanted, Math.Min(20_000 / ofOne, 100_000 / ofAll)), turns, $"{way} {hero} {enemy} {stage}");
                    lowered += turns < wanted ? 1 : 0;
                }
            }
        }

        Assert.IsGreaterThan(10, lowered);
    }

    private static TrainingSettings WithSpeeds(TrainingSettings settings, int hero, int enemy) =>
        settings with { ActorSpeed = hero, Enemies = settings.Enemies with { Speed = enemy } };

    private static EnemyAmount Amount(EnemyWay way, string value) =>
        new(way, decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture));

    private static Training Create(TrainingSettings settings, TrainingStageSettings[]? stages) =>
        Training.Create(3, new StartTrainingCommand(settings, 1, stages), 1, new DateTimeOffset(2026, 12, 31, 8, 0, 0, TimeSpan.Zero));

    /// <summary>The largest whole number whose square is not above this one; -1 for a number below 0.</summary>
    private static BigInteger Root(BigInteger number)
    {
        if (number < 0)
        {
            return -1;
        }

        BigInteger low = 0, high = number + 1;
        while (high - low > 1)
        {
            var middle = (low + high) / 2;
            (low, high) = middle * middle <= number ? (middle, high) : (low, middle);
        }

        return low;
    }

    /// <summary>Notes the width of the map and the number of the enemies of every episode in which one of them acts.</summary>
    private sealed class CountingBrain : IDecisionService
    {
        private readonly Lock gate = new();
        private readonly List<(int Width, int Count)> seen = [];

        public IReadOnlyList<(int Width, int Count)> Seen
        {
            get
            {
                lock (gate)
                {
                    return [.. seen];
                }
            }
        }

        public IEpisodeDecisions StartEpisode(DecisionSetup setup) =>
            new Episode(this, setup.Actors.Count(actor => actor.Side == ActorSide.Enemy));

        private sealed class Episode(CountingBrain brain, int count) : IEpisodeDecisions
        {
            public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
                IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
            {
                var observation = observations.Single();
                lock (brain.gate)
                {
                    brain.seen.Add((observation.GridWidth, count));
                }

                return ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                    [new ActorDecision(observation.ActorId, ActorAction.Stay)]);
            }
        }
    }
}
