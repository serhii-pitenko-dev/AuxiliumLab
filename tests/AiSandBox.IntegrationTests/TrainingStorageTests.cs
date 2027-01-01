using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Trainings in the real database: mappings, the choice from two tables, and every end of a run. The trainer is in memory; it
/// says "stay" to every game and never learns.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingStorageTests
{
    /// <summary>
    /// An actor that only stays loses every episode after exactly 150 steps. A rollout has 2,048 steps in each of 8 games, so
    /// 13 whole episodes in each, 104 in all. The 14th ones are dropped at the end of the stage.
    /// </summary>
    private static readonly StartTrainingCommand Short = new(
        new TrainingSettings { BlockSharePercent = 10, ExitReward = 2.25m, Penalty = -0.5m, ActorSpeed = 1 },
        Seed: -7,
        [new(10, 10, 100, 150), new(20, 10, 100, 150)]);

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task TrainingIsSavedFromItsStartToItsDeletion()
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var started = await StartAsync(scenario, Short with { Name = "Mine" });
        await trainer.UntilHeldAsync();

        var progress = await GetAsync(scenario, started.Id);
        Assert.AreEqual((TrainingState.Running, null), (progress.State, progress.Queue));
        Assert.AreEqual(Short.Settings, progress.Settings);
        Assert.AreEqual("9.9", progress.Trainer!.Versions["torch"]);
        await RenameAsync(scenario, started.Id, "Yours");
        trainer.Release();
        progress = await UntilAsync(scenario, started.Id, TrainingState.Completed);

        Assert.AreEqual(("Yours", -7L, true, true), (progress.Name, progress.Seed, progress.ThresholdNotReached, progress.HasUsableModel));
        Assert.AreSequenceEqual(Short.Stages!, progress.Stages.Select(stage => stage.Settings));
        Assert.IsTrue(progress.Stages.All(stage => stage is
        {
            State: TrainingStageState.NotReached, Episodes: 104, Games: 8, StepsPerGame: 2048, FoundExitRate: 0, AverageWonSteps: null,
        }));
        Assert.AreSequenceEqual(
            ["1 2 3000000 02"],
            await QueryAsync(scenario, "SELECT concat_ws(' ', training_id, stage, length(onnx), encode(substr(onnx, 1, 1), 'hex')) "
                + "FROM simulation.trained_models"));
        Assert.AreEqual(new ModelSummary(1, "Yours", ActorSide.Hero, 5, SeesEnemies: false, TrainingFailed: false), (await ListModelsAsync(scenario)).Single());

        await Get<ICancelTraining>(scenario).ExecuteAsync(started.Id, TestContext.CancellationToken);
        Assert.AreSequenceEqual(
            ["0 0 0"],
            await QueryAsync(scenario, "SELECT concat_ws(' ', (SELECT count(*) FROM simulation.trainings), "
                + "(SELECT count(*) FROM simulation.training_stages), (SELECT count(*) FROM simulation.trained_models))"));
    }

    [TestMethod]
    public async Task StartsAtTheSameTimeShareKeysNamesAndTheQueue()
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        await StartAsync(scenario, Short);
        await trainer.UntilHeldAsync();

        var keys = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => StartAsync(scenario, Short with { RequestKey = "key" })));
        Assert.HasCount(1, keys.Select(answer => answer.Id).Distinct());
        Assert.HasCount(1, keys.Where(answer => answer.Created));
        var names = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            try
            {
                return (await StartAsync(scenario, Short with { Name = "Same" })).Created;
            }
            catch (TrainingNameTakenException)
            {
                return false;
            }
        }));
        Assert.HasCount(1, names.Where(created => created));
        var series = await scenario.StartSeriesAsync(1);

        var trainings = await Get<IListTrainings>(scenario).ExecuteAsync(0, 10, TestContext.CancellationToken);
        Assert.AreEqual(3, trainings.Total);
        Assert.AreSequenceEqual([2, 1, null], trainings.Items.Select(item => item.Queue?.Before));
        var place = (await Get<IGetSeries>(scenario).ExecuteAsync(series.Id, TestContext.CancellationToken)).Queue!;
        Assert.AreEqual((3, QueueItemKind.Training, 1L), (place.Before, place.HeldBy!.Kind, place.HeldBy.Id));

        trainer.Release();
        await scenario.WaitForStateAsync(series.Id, "Completed");
        Assert.AreEqual(3, trainer.Opened);
    }

    [TestMethod]
    public async Task FailureAndRestartKeepTheModelOfTheFirstStage()
    {
        var trainer = new Trainer { HoldsStage = 2 };
        await using var scenario = await StartAsync(trainer);
        var interrupted = await StartAsync(scenario, Short);
        await trainer.UntilHeldAsync();
        await scenario.StopHostAsync();
        trainer.Release();
        trainer.FailsStage = 2;
        await scenario.RestartAsync();
        var failed = await StartAsync(scenario, Short);

        var failure = (await UntilAsync(scenario, failed.Id, TrainingState.Failed)).Failure!;
        Assert.AreEqual(
            (TrainingFailureReason.TrainerFailed, 2, "text of the trainer"), (failure.Reason, failure.Stage, failure.TrainerText));
        Assert.HasCount(32, failure.TraceId!);
        failure = (await GetAsync(scenario, interrupted.Id)).Failure!;
        Assert.AreEqual((TrainingFailureReason.Interrupted, 2, null), (failure.Reason, failure.Stage, failure.TraceId));
        Assert.AreSequenceEqual(
            [(failed.Id, true), (interrupted.Id, true)],
            (await ListModelsAsync(scenario)).Select(model => (model.Id, model.TrainingFailed)));
    }

    /// <summary>
    /// Spec 0021, AC-55 and AC-56, through the API: a training that has failed in its second stage, which stays Running, with saved
    /// times below a second. No time is left.
    /// </summary>
    [TestMethod]
    public async Task TimePerEpisodeIsThatOfTheSavedTimes()
    {
        var trainer = new Trainer { FailsStage = 2 };
        await using var scenario = await StartAsync(trainer);
        var started = await StartAsync(scenario, Short);
        trainer.Release();
        await UntilAsync(scenario, started.Id, TrainingState.Failed);
        await scenario.ExecuteAsync(
            "UPDATE simulation.training_stages SET running_time = '0.123456 s', episodes = 7 WHERE number = 1; "
            + "UPDATE simulation.training_stages SET running_time = '0.9 s', episodes = 3 WHERE number = 2");

        var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{started.Id}");

        Assert.AreEqual(("Failed", "Running", null), (training.State, training.Stages[1].State, training.TimeLeft));
        Assert.AreEqual(0.123456 / 7, training.Stages[0].SecondsPerEpisode!.Value, 1e-12);
        Assert.AreEqual(0.3, training.Stages[1].SecondsPerEpisode!.Value, 1e-12);
        Assert.AreEqual(0.1023456, training.SecondsPerEpisode!.Value, 1e-12);

        await scenario.ExecuteAsync("UPDATE simulation.training_stages SET episodes = 0");
        training = await scenario.ReadAsync<TrainingDto>($"/trainings/{started.Id}");
        Assert.IsNull(training.SecondsPerEpisode);
        Assert.IsTrue(training.Stages.All(stage => stage.SecondsPerEpisode is null));
    }

    /// <summary>Spec 0021, requirement 28: also with the value 0, and after a restart of Host. Only a fixed number has its column.</summary>
    [TestMethod]
    public async Task WayAndValueOfTheEnemiesAreKept()
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var saved = new Dictionary<long, TrainingSettings>();
        foreach (var amount in new EnemyAmount[]
        {
            new(EnemyWay.FixedNumber, 3), new(EnemyWay.PercentOfCells, 1.25m), new(EnemyWay.Per10x10ByArea, 1.25m),
            new(EnemyWay.Per10x10BySide, 3), new(EnemyWay.Per10x10BySide, 0),
        })
        {
            var settings = TrainingSettings.GetDefaults(LearningMode.Hero, hasEnemies: amount.Value > 0);
            settings = settings with { Enemies = settings.Enemies with { Amount = amount } };
            var started = await StartAsync(scenario, new StartTrainingCommand(settings, Seed: 1));
            saved.Add(started.Id, settings);
        }

        await trainer.UntilHeldAsync();
        await scenario.StopHostAsync();
        trainer.Release();
        await scenario.RestartAsync();

        foreach (var (id, settings) in saved)
        {
            Assert.AreEqual(settings, (await GetAsync(scenario, id)).Settings);
        }

        Assert.AreSequenceEqual(
            ["1 3.00 3", "2 1.25 -", "3 1.25 -", "4 3.00 -", "4 0.00 -"],
            await QueryAsync(
                scenario,
                "SELECT concat_ws(' ', enemy_way, enemy_value, coalesce(enemy_count::text, '-')) FROM simulation.trainings ORDER BY id"));
    }

    /// <summary>Spec 0023, AC-19: the prices of a hit of both sides, and no rewards for a side that does not learn.</summary>
    [TestMethod]
    public async Task PricesOfAHitAreKept()
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var saved = new Dictionary<long, TrainingSettings>();
        foreach (var mode in new[] { LearningMode.Hero, LearningMode.Enemies, LearningMode.BothAtOnce })
        {
            var settings = TrainingSettings.GetDefaults(mode, hasEnemies: true);
            settings = settings with
            {
                Enemies = settings.Enemies with { Amount = new EnemyAmount(EnemyWay.FixedNumber, 1) },
                WallPenalty = settings.WallPenalty is null ? null : -0.0001m,
                EnemyRewards = settings.EnemyRewards is { } rewards ? rewards with { WallPenalty = -0.005m } : null,
            };
            var started = await StartAsync(scenario, new StartTrainingCommand(settings, Seed: 1));
            saved.Add(started.Id, settings);
        }

        await trainer.UntilHeldAsync();
        await scenario.StopHostAsync();
        trainer.Release();
        await scenario.RestartAsync();

        foreach (var (id, settings) in saved)
        {
            Assert.AreEqual(settings, (await GetAsync(scenario, id)).Settings);
        }

        Assert.AreSequenceEqual(
            ["-0.0001 -", "- -0.0050", "-0.0001 -0.0050"],
            await QueryAsync(
                scenario,
                "SELECT concat_ws(' ', coalesce(wall_penalty::text, '-'), coalesce(enemy_wall_penalty::text, '-')) "
                + "FROM simulation.trainings ORDER BY id"));
    }

    /// <summary>Spec 0021, AC-14: the defaults of a request, and a training that was saved with the 80 of before.</summary>
    [TestMethod]
    public async Task ThresholdIsThatOfTheTraining()
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        await PostAsync(scenario, new StartTrainingDto { Seed = 1 });
        await trainer.UntilHeldAsync();
        var enemies = new EnemySettingsDto { Count = 1 };
        StartTrainingStageDto[] stages =
        [
            new() { Width = 10, Height = 10, Episodes = 100, MaxTurns = 5, WithEnemies = false },
            new() { Width = 10, Height = 10, Episodes = 100, MaxTurns = 5, WithEnemies = true },
        ];
        var with = await PostAsync(scenario, new StartTrainingDto { Seed = 1, Enemies = enemies, Stages = stages });
        var joint = await PostAsync(scenario, new StartTrainingDto { Seed = 1, Learns = "BothAtOnce", Enemies = enemies });
        var typed = await PostAsync(scenario, new StartTrainingDto { Seed = 1, Enemies = enemies, ThresholdPercent = 55, Stages = stages });
        var old = await PostAsync(scenario, new StartTrainingDto { Seed = 1, Stages = [stages[0], stages[0]] });
        await scenario.ExecuteAsync($"UPDATE simulation.trainings SET threshold_percent = 80 WHERE id = {old}");

        await AssertThresholdsAsync(1, 55, 55, 55, 55);
        await AssertThresholdsAsync(with, 30, 80, 30);
        await AssertThresholdsAsync(typed, 55, 80, 55);
        await AssertThresholdsAsync(old, 80, 80, 80);
        var both = await scenario.ReadAsync<TrainingDto>($"/trainings/{joint}");
        Assert.IsNull(both.ThresholdPercent);
        Assert.IsTrue(both.Stages.All(stage => stage.ThresholdPercent is null));

        await scenario.StopHostAsync();
        trainer.Release();
        await scenario.RestartAsync();
        await AssertThresholdsAsync(old, 80, 80, 80);

        async Task AssertThresholdsAsync(long id, int common, params int[] ofStages)
        {
            var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
            Assert.AreEqual(common, training.ThresholdPercent);
            Assert.AreSequenceEqual(ofStages.Take(training.Stages.Count), training.Stages.Select(stage => stage.ThresholdPercent!.Value));
        }
    }

    /// <summary>
    /// Spec 0021, AC-31: the proposal, a start without stages (on 30x30) and one with stages without turns are the same in the
    /// database. 5.44% are 49 enemies there, so their steps lower the turns of the last stage.
    /// </summary>
    [TestMethod]
    [DataRow("Enemies", "PercentOfCells", "5.44", 202)]
    [DataRow("Hero", "Per10x10ByArea", "5.44", 202)]
    [DataRow("BothAtOnce", "Per10x10BySide", "3", 600)]
    public async Task StagesWithoutTurnsGetThoseOfTheProposal(string learns, string way, string value, int lastTurns)
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var speed = lastTurns == 202 ? 10 : 2;
        var proposed = await scenario.ReadAsync<ProposedStageDto[]>(
            $"/trainings/proposed-stages?width=30&height=30&actorSpeed=3&learns={learns}&enemyWay={way}&enemyValue={value}&enemySpeed={speed}");
        var start = new StartTrainingDto
        {
            Learns = learns,
            Seed = 1,
            ActorSpeed = 3,
            Enemies = new EnemySettingsDto
            {
                Way = way, Value = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture), Speed = speed,
            },
        };

        var without = await PostAsync(scenario, start);
        var withoutTurns = await PostAsync(scenario, start with
        {
            Stages =
            [
                .. proposed.Select(stage => new StartTrainingStageDto
                {
                    Width = stage.Width, Height = stage.Height, WithEnemies = stage.WithEnemies, Episodes = stage.Episodes,
                }),
            ],
        });

        Assert.AreEqual(lastTurns, proposed[^1].MaxTurns);
        foreach (var id in new[] { without, withoutTurns })
        {
            Assert.AreSequenceEqual(
                proposed,
                (await scenario.ReadAsync<TrainingDto>($"/trainings/{id}")).Stages.Select(stage => new ProposedStageDto(
                    stage.Width, stage.Height, stage.EpisodesToPlay, stage.MaxTurns, stage.WithEnemies, stage.EnemyCount)));
        }
    }

    private static async Task<long> PostAsync(SeriesScenario scenario, StartTrainingDto training)
    {
        var (status, text, _) = await scenario.PostAsync("/trainings", training);
        Assert.AreEqual(System.Net.HttpStatusCode.Created, status, text);
        return System.Text.Json.JsonElement.Parse(text).GetProperty("id").GetInt64();
    }

    private static T Get<T>(SeriesScenario scenario)
        where T : notnull => scenario.Host.Services.GetRequiredService<T>();

    private Task<SeriesScenario> StartAsync(Trainer trainer) => SeriesScenario.StartAsync(
        server,
        TestContext.CancellationToken,
        configure: services => services
            .AddSingleton<ITrainer>(trainer)
            .AddSingleton<ITrainedModelLoader>(new ModelLoader()));

    private Task<StartedTraining> StartAsync(SeriesScenario scenario, StartTrainingCommand command) =>
        Get<IStartTraining>(scenario).ExecuteAsync(command, TestContext.CancellationToken);

    private Task RenameAsync(SeriesScenario scenario, long id, string name) =>
        Get<IRenameTraining>(scenario).ExecuteAsync(id, name, TestContext.CancellationToken);

    private Task<TrainingProgress> GetAsync(SeriesScenario scenario, long id) =>
        Get<IGetTraining>(scenario).ExecuteAsync(id, TestContext.CancellationToken);

    private Task<IReadOnlyList<ModelSummary>> ListModelsAsync(SeriesScenario scenario) =>
        Get<IListModels>(scenario).ExecuteAsync(TestContext.CancellationToken);

    private Task<string[]> QueryAsync(SeriesScenario scenario, string sql) =>
        PostgresServer.QueryAsync(scenario.Database, sql, TestContext.CancellationToken);

    private async Task<TrainingProgress> UntilAsync(SeriesScenario scenario, long id, TrainingState state)
    {
        TrainingProgress? progress = null;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                progress = await GetAsync(scenario, id);
                return (progress.State == state, $"Last seen: {progress}");
            },
            TestContext.CancellationToken);
        return progress!;
    }

    /// <summary>Holds the first training at the start of a stage.</summary>
    private sealed class Trainer : ITrainer
    {
        private readonly TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int opened;

        public int HoldsStage { get; init; } = 1;

        public int FailsStage { get; set; }

        public int Opened => Volatile.Read(ref opened);

        public Task UntilHeldAsync() => held.Task.WaitAsync(TimeSpan.FromSeconds(60));

        public void Release() => release.TrySetResult();

        public Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new TrainerStatus(IsReachable: true, IsBusy: false));

        public Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref opened);
            return Task.FromResult<ITrainerSession>(new Session(this));
        }

        private sealed class Session(Trainer trainer) : ITrainerSession
        {
            private int number;

            public TrainerStarted Start { get; } = new(
                new Dictionary<string, string> { ["batch_size"] = "256" }, new Dictionary<string, string> { ["torch"] = "9.9" });

            public async Task<TrainerActions> StartStageAsync(
                TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken)
            {
                if (++number == trainer.HoldsStage)
                {
                    trainer.held.TrySetResult();
                    await trainer.release.Task.WaitAsync(cancellationToken);
                }

                return Choose(deciders);
            }

            public Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
                Task.FromResult(Choose(gameSteps.Deciders));

            public Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken)
            {
                if (number == trainer.FailsStage)
                {
                    throw new TrainerFailedException("it reported an error", "text of the trainer");
                }

                // As large as a real one.
                var onnx = new byte[3_000_000];
                onnx[0] = (byte)number;
                return Task.FromResult(new TrainerModels(
                    new Dictionary<ActorSide, byte[]> { [ActorSide.Hero] = onnx },
                    new Dictionary<ActorSide, int> { [ActorSide.Hero] = 1 },
                    new Dictionary<ActorSide, LearningFigures> { [ActorSide.Hero] = new(256, 0.5, 0.25) }));
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;

            private static TrainerActions Choose(IReadOnlyList<DecidingActor> deciders) => new(
                [.. deciders.Select(_ => ActorAction.Stay)],
                new Dictionary<ActorSide, int> { [ActorSide.Hero] = 0 },
                new Dictionary<ActorSide, LearningFigures>());
        }
    }

    private sealed class ModelLoader : ITrainedModelLoader
    {
        public ITrainedModel Load(TrainedModelFile file) => new Model(file.VisionRadius);
    }

    private sealed record Model(int VisionRadius) : ITrainedModel
    {
        public void Dispose()
        {
        }
    }
}
