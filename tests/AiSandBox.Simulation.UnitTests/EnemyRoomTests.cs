using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The room for the enemies on a map, and the number that a user gives a stage (spec 0023, requirements 1 to 9).</summary>
[TestClass]
public sealed class EnemyRoomTests
{
    private const long Seed = 41;

    private static readonly DateTimeOffset Now = new(2027, 1, 1, 8, 0, 0, TimeSpan.Zero);

    /// <summary>The table of requirement 7.</summary>
    [TestMethod]
    [DataRow(2, 1, 1, 20, 0, 0)]
    [DataRow(3, 1, 1, 50, 1, 1)]
    [DataRow(2, 2, 1, 20, 2, 2)]
    [DataRow(3, 3, 1, 50, 7, 4)]
    [DataRow(5, 5, 1, 20, 23, 19)]
    [DataRow(5, 5, 3, 20, 9, 8)]
    [DataRow(10, 1, 2, 20, 7, 7)]
    [DataRow(10, 10, 5, 20, 54, 44)]
    [DataRow(10, 10, 9, 20, 9, 8)]
    [DataRow(10, 10, 1, 20, 98, 50)]
    [DataRow(2, 10, 3, 0, 9, 9)]
    [DataRow(5, 5, 5, 20, 0, 0)]
    public async Task LimitIsThatOfTheSpecAndOneMoreIsRefused(
        int width, int height, int distance, int blocks, int cells, int limit)
    {
        Assert.AreEqual(cells, EnemyAmount.GetCells(width, height, distance));
        Assert.AreEqual(limit, EnemyAmount.GetLimit(width, height, distance, blocks));

        var map = new MapSettings { Width = width, Height = height, EnemyDistance = distance, BlockSharePercent = blocks };
        await using var host = new SeriesTestHost();
        await host.StartReadyWorkerAsync();
        foreach (var start in new Func<EnemyAmount, Task>[]
        {
            async amount =>
            {
                var run = await host.StartLiveRunAsync(new LiveRunSettings { Map = map, EnemyAmount = amount, MaxTurns = 1 }, Seed);
                await host.UntilLiveRunEndedAsync(run);
            },
            amount => host.StartAsync(new StartSeriesCommand(
                new SeriesSettings { Episodes = 1, Map = map, EnemyAmount = amount, MaxTurns = 1 }, Seed, Threads: null)),
            amount => host.SavePresetAsync($"preset {amount.Value}", new PresetSettings { Map = map, EnemyAmount = amount }),
        })
        {
            await start(EnemyAmount.Fixed(0));
            if (limit > 0)
            {
                await start(EnemyAmount.Fixed(limit));
            }

            var refused = await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => start(EnemyAmount.Fixed(limit + 1)));
            Assert.AreEqual("Enemies.Count", refused.Setting);
        }

        if (distance < width)
        {
            var settings = WithDistance(EnemyAmount.Fixed(1), distance) with { BlockSharePercent = blocks };
            TrainingStageSettings stage = new(width, height, 100, 1, WithEnemies: true);
            if (limit > 0)
            {
                Create(settings, stage with { EnemyCount = limit });
            }

            AssertRefused(
                limit > 0 ? "Stages[0].EnemyCount" : "Enemies.Count",
                settings,
                limit > 0 ? stage with { EnemyCount = limit + 1 } : stage);
        }
    }

    /// <summary>Also without a setting, when the map has the number itself.</summary>
    [TestMethod]
    public void NumberOfTheMapIsCheckedOnlyForNewWork()
    {
        var map = new MapSettings { Width = 5, Height = 5, EnemyDistance = 3, EnemyCount = 9 };

        var refused = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => EnemyRules.Calculate(map, null));

        Assert.AreEqual("EnemyCount", refused.Setting);

        // What is saved already plays on, with the enemies that find a place.
        EpisodeSetupValidator.Validate(new EpisodeSetup { Seed = 1, Map = map });
    }

    [TestMethod]
    public void LargestValueInTheErrorIsPossibleAndTheNextIsNot()
    {
        TrainingStageSettings stage = new(10, 10, 100, 1, WithEnemies: true);

        var refused = AssertRefused("Enemies.Value", WithDistance(Percent(8.5m), 9), stage);

        Assert.Contains("gives 9 enemies on a map of stage 1 with 10x10, but at most 8 are possible. The largest value there is 8.49.", refused);
        Create(WithDistance(Percent(8.49m), 9), stage);
    }

    /// <summary>The stage that allows the least is named, not the largest one.</summary>
    [TestMethod]
    public void StageWithTheLeastRoomIsNamed()
    {
        TrainingStageSettings large = new(30, 30, 100, 1, WithEnemies: true);
        var settings = WithDistance(EnemyAmount.Fixed(20), 1);

        Assert.Contains("stage 3", AssertRefused(
            "Enemies.Count", settings, large, large with { Width = 5, Height = 5 }, large with { Width = 3, Height = 3 }));
        Create(settings, large, large with { Width = 3, Height = 3, WithEnemies = false });
    }

    /// <summary>Limits of all stages, then the distance, then the number, then the turns. Always one error.</summary>
    [TestMethod]
    public void ChecksHaveTheOrderOfTheSpec()
    {
        TrainingStageSettings wrong = new(5, 5, 100, 10_000, WithEnemies: true, EnemyCount: 50);
        var settings = WithDistance(EnemyAmount.Fixed(1), 5);

        AssertRefused("Stages[1].Height", settings, wrong, wrong with { Height = 0 });
        AssertRefused("Stages[1].EnemyCount", settings, wrong, wrong with { EnemyCount = 51 });
        var message = AssertRefused("Enemies.Distance", settings, wrong with { Width = 30 }, wrong);
        Assert.Contains("is 5", message);
        Assert.Contains("stage 2 has 5", message);
        Assert.Contains("a smaller distance, a wider stage, or a stage without enemies", message);
        AssertRefused("Stages[0].EnemyCount", WithDistance(EnemyAmount.Fixed(1), 4), wrong);
        AssertRefused("Stages[0].MaxTurns", WithDistance(EnemyAmount.Fixed(1), 4), wrong with { EnemyCount = 1 });

        // On 3x1 a distance of 2 leaves only the exit.
        AssertRefused("Enemies.Count", WithDistance(EnemyAmount.Fixed(1), 2), new TrainingStageSettings(3, 1, 100, 1, true));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(51)]
    public void NumberOfAStageHasLimits(int count) => AssertRefused(
        "Stages[0].EnemyCount",
        WithDistance(EnemyAmount.Fixed(1), 5),
        new TrainingStageSettings(30, 30, 100, 1, WithEnemies: true, EnemyCount: count));

    [TestMethod]
    public void StageWithoutEnemiesHasNoNumber()
    {
        TrainingStageSettings with = new(30, 30, 100, 1, WithEnemies: true);
        var without = with with { WithEnemies = false, EnemyCount = 3 };

        AssertRefused("Stages[1].EnemyCount", WithDistance(EnemyAmount.Fixed(1), 5), with, without);
        AssertRefused("Stages[0].EnemyCount", new TrainingSettings(), without);
    }

    /// <summary>0.5% of 150x100 are 75 enemies: only an error where the rule counts.</summary>
    [TestMethod]
    public void NumberOfAStageReplacesTheRuleEverywhere()
    {
        var settings = WithDistance(Percent(0.5m), 5);
        TrainingStageSettings large = new(150, 100, 100, 3000, WithEnemies: true);
        AssertRefused("Enemies.Value", settings, large);

        var training = Create(settings, large with { EnemyCount = 5 });

        var saved = training.Stages.Single().Settings;
        Assert.AreEqual(5, saved.EnemyCount);
        Assert.AreEqual(5, settings.GetEnemyCount(saved));
        Assert.AreEqual(5, settings.GetMap(saved).EnemyCount);
        AssertRefused("Stages[0].MaxTurns", settings, large with { EnemyCount = 50 });
        Create(settings, large with { EnemyCount = 50, MaxTurns = 970 });
        Assert.AreEqual(970, ProposedStages.GetDefaultTurns(150, 100, settings, withEnemies: true, givenCount: 50));
    }

    [TestMethod]
    public void NameTellsThatAStageHasANumberOfItsOwn()
    {
        var settings = WithDistance(new EnemyAmount(EnemyWay.Per10x10BySide, 3), 5);
        TrainingStageSettings stage = new(30, 30, 100, 1, WithEnemies: true);

        Assert.AreEqual("PPO hero 30x30 b20 r5 s3 e3s #3", Create(settings, stage, stage).Name);
        Assert.AreEqual("PPO hero 30x30 b20 r5 s3 e3sm #3", Create(settings, stage, stage with { EnemyCount = 9 }).Name);
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(2, 0)]
    [DataRow(151, 1)]
    [DataRow(2, 101)]
    public void StageOutsideTheLimitsOfAMapIsRefused(int width, int height) =>
        Assert.ThrowsExactly<InvalidEpisodeSetupException>(
            () => Create(new TrainingSettings(), new TrainingStageSettings(width, height, 100, 1)));

    [TestMethod]
    [DataRow(2, 1)]
    [DataRow(2, 100)]
    [DataRow(150, 1)]
    public void StageCanBeAsSmallAsAnyMap(int width, int height) =>
        Create(new TrainingSettings(), new TrainingStageSettings(width, height, 100, 1));

    /// <summary>With the distance 9 there is room for 8 on 10x10, so the proposal begins with 20x20.</summary>
    [TestMethod]
    public void ProposalLeavesOutStagesWithoutRoom()
    {
        var settings = WithDistance(EnemyAmount.Fixed(10), 9);

        Assert.AreEqual("10x10 False, 20x20 True, 30x30 True", GetSizes(ProposedStages.Create(30, 30, settings)));
        Assert.AreEqual(
            "10x10 False, 20x20 True, 30x30 True",
            GetSizes(Training.Create(3, new StartTrainingCommand(settings, 1), 1, Now).Stages.Select(stage => stage.Settings)));
        Assert.AreEqual(
            "Enemies.Count",
            Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => ProposedStages.Create(10, 10, settings)).Setting);

        // Without blocks there is room for 9.
        var without = settings with { BlockSharePercent = 0, Enemies = settings.Enemies with { Amount = EnemyAmount.Fixed(9) } };
        Assert.AreEqual("10x10 False, 10x10 True", GetSizes(ProposedStages.Create(10, 10, without)));

        static string GetSizes(IEnumerable<TrainingStageSettings> stages) =>
            string.Join(", ", stages.Select(stage => $"{stage.Width}x{stage.Height} {stage.WithEnemies}"));
    }

    /// <summary>What is wrong is said before the trainer is asked; what is right is refused because it is off.</summary>
    [TestMethod]
    public async Task WrongTrainingIsRefusedAlsoWhenTheTrainerIsOff()
    {
        await using var host = new SeriesTestHost();
        host.Trainer.Status = new TrainerStatus(IsReachable: false, IsBusy: false);
        var settings = WithDistance(EnemyAmount.Fixed(1), 5);
        TrainingStageSettings stage = new(10, 10, 100, 1, WithEnemies: true, EnemyCount: 45);

        await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(
            () => host.StartTrainingAsync(new StartTrainingCommand(settings, Seed, [stage])));
        await Assert.ThrowsExactlyAsync<TrainerNotAvailableException>(
            () => host.StartTrainingAsync(new StartTrainingCommand(settings, Seed, [stage with { EnemyCount = 44 }])));
    }

    /// <summary>Of all ended ones, not of the last 1,000. Null stays null without enemies.</summary>
    [TestMethod]
    public void GamesWithFewerEnemiesAreCountedOverTheWholeStage()
    {
        var result = new EpisodeResult(EpisodeOutcome.TurnLimitReached, 1, 1, 0, 1, 1);
        var (with, without) = (new StageOutcomes(enemyCount: 3), new StageOutcomes(enemyCount: 0));
        Assert.AreEqual((0L, null), (with.Counts.GamesWithFewerEnemies, without.Counts.GamesWithFewerEnemies));

        for (var number = 0; number < 2500; number++)
        {
            with.Add(result, placedEnemies: number < 40 ? 2 : 3);
            without.Add(result, placedEnemies: 0);
        }

        Assert.AreEqual((40L, null), (with.Counts.GamesWithFewerEnemies, without.Counts.GamesWithFewerEnemies));
    }

    /// <summary>
    /// The hero makes one step and nothing else can end an episode, so every message ends all games and the ended ones are the first
    /// ones. The number of the stage counts and not the rule.
    /// </summary>
    [TestMethod]
    public async Task TrainingCountsTheGamesWithFewerEnemiesThanItsStageHas()
    {
        await using var host = new SeriesTestHost(decisions: new DelegateDecisionService(
            observation => ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                [new ActorDecision(observation.ActorId, ActorAction.Stay)])));
        await host.StartReadyWorkerAsync();
        var settings = WithDistance(EnemyAmount.Fixed(1), 3) with { ActorSpeed = 1, ThresholdPercent = 1 };
        settings = settings with { Enemies = settings.Enemies with { Speed = 1, Brain = BrainKind.Random } };
        TrainingStageSettings crowded = new(5, 5, 1200, 1, WithEnemies: true, EnemyCount: 8);

        var id = await host.StartTrainingAsync(new StartTrainingCommand(
            settings, Seed, [crowded, crowded with { EnemyCount = null }, crowded with { WithEnemies = false, EnemyCount = null }]));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);

        var stages = (await host.GetTrainingAsync(id)).Stages;
        var map = settings.GetMap(crowded);
        var expected = Enumerable.Range(1, (int)stages[0].Episodes).Count(
            number => MapGenerator.Generate(map, EpisodeSeed.DeriveForTraining(Seed, number)).CountEnemies() < 8);
        Assert.IsInRange(1, (int)stages[0].Episodes - 1, expected);
        Assert.AreSequenceEqual([expected, 0L, null], stages.Select(stage => stage.GamesWithFewerEnemies));
    }

    private static EnemyAmount Percent(decimal value) => new(EnemyWay.PercentOfCells, value);

    private static TrainingSettings WithDistance(EnemyAmount amount, int distance)
    {
        var settings = TrainingDefaults.Get(LearningMode.Hero, amount);
        return settings with { Enemies = settings.Enemies with { Distance = distance } };
    }

    private static Training Create(TrainingSettings settings, params TrainingStageSettings[] stages) =>
        Training.Create(3, new StartTrainingCommand(settings, 1, stages), 1, Now);

    /// <summary>Returns the message.</summary>
    private static string AssertRefused(string setting, TrainingSettings settings, params TrainingStageSettings[] stages)
    {
        var refused = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => Create(settings, stages));
        Assert.AreEqual(setting, refused.Setting);
        return refused.Message;
    }
}
