using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Trainings in the real database: mappings, the choice from two tables, and every end of a run. The trainer is in memory; it
/// says "up" to every game and never learns.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingStorageTests
{
    /// <summary>One turn for an episode on 10x10, so nearly every one is lost at once: 2,048 of them in each of 8 games.</summary>
    private static readonly StartTrainingCommand Short = new(
        new TrainingSettings { LargestMap = 20, BlockSharePercent = 10, ExitReward = 2.25m, Penalty = -0.5m, ActorSpeed = 1 },
        Seed: -7,
        [new(10, 100, 1), new(20, 100, 1)]);

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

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
            State: TrainingStageState.NotReached, Episodes: 16_384, Games: 8, StepsPerGame: 2048,
        }));
        Assert.AreSequenceEqual(
            ["1 2 3000000 02"],
            await QueryAsync(scenario, "SELECT concat_ws(' ', training_id, stage, length(onnx), encode(substr(onnx, 1, 1), 'hex')) "
                + "FROM simulation.trained_models"));
        Assert.AreEqual(new ModelSummary(1, "Yours", 5, false), (await ListModelsAsync(scenario)).Single());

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

    /// <summary>Series and presets with a model come with the next task, so their columns are written here.</summary>
    [TestMethod]
    public async Task ModelInUseIsKeptAndAnEndedSeriesKeepsItsName()
    {
        await using var scenario = await StartAsync(new Trainer { HoldsStage = 0 });
        var id = (await StartAsync(scenario, Short with { Name = "Mine" })).Id;
        await UntilAsync(scenario, id, TrainingState.Completed);
        var series = await scenario.RunSeriesAsync(new StartSeriesDto { Episodes = 1, Seed = 1 });
        await ExecuteAsync(scenario, $"UPDATE simulation.series SET model_id = {id}; UPDATE simulation.presets SET model_id = {id}");

        var refused = await Assert.ThrowsExactlyAsync<ModelInUseException>(() =>
            Get<ICancelTraining>(scenario).ExecuteAsync(id, TestContext.CancellationToken));
        Assert.IsEmpty(refused.SeriesIds);
        Assert.AreSequenceEqual(["Default"], refused.PresetNames);

        await ExecuteAsync(scenario, "UPDATE simulation.presets SET model_id = NULL");
        await Get<ICancelTraining>(scenario).ExecuteAsync(id, TestContext.CancellationToken);
        Assert.AreSequenceEqual(
            [$"{series.Id} {id} Mine"],
            await QueryAsync(scenario, "SELECT concat_ws(' ', id, model_id, deleted_model_name) FROM simulation.series"));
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

    private Task ExecuteAsync(SeriesScenario scenario, string sql) =>
        PostgresServer.ExecuteAsync(scenario.Database, sql, TestContext.CancellationToken);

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
            private ActorAction[] actions = [];

            public TrainerStarted Start { get; } = new(
                new Dictionary<string, string> { ["batch_size"] = "256" }, new Dictionary<string, string> { ["torch"] = "9.9" });

            public async Task<IReadOnlyList<ActorAction>> StartStageAsync(
                TrainerStage stage, ReadOnlyMemory<float> inputs, CancellationToken cancellationToken)
            {
                actions = [.. Enumerable.Repeat(ActorAction.Up, stage.Games)];
                if (++number == trainer.HoldsStage)
                {
                    trainer.held.TrySetResult();
                    await trainer.release.Task.WaitAsync(cancellationToken);
                }

                return actions;
            }

            public Task<IReadOnlyList<ActorAction>> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
                Task.FromResult<IReadOnlyList<ActorAction>>(actions);

            public Task<byte[]> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken)
            {
                if (number == trainer.FailsStage)
                {
                    throw new TrainerFailedException("it reported an error", "text of the trainer");
                }

                // As large as a real one.
                var onnx = new byte[3_000_000];
                onnx[0] = (byte)number;
                return Task.FromResult(onnx);
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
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
