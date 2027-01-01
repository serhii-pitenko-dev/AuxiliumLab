using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Commands.StartExperiment;
using AiSandBox.Simulation.Application.Commands.StartLiveRun;
using AiSandBox.Simulation.Application.Commands.StartTraining;
using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Application.Queries.GetExperiment;
using AiSandBox.Simulation.Application.Queries.GetRecording;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.GetSeriesResults;
using AiSandBox.Simulation.Application.Queries.GetTraining;
using AiSandBox.Simulation.Application.Queries.GetTrainingPoints;
using AiSandBox.Simulation.Application.Queries.ListExperiments;
using AiSandBox.Simulation.Application.Queries.ListModels;
using AiSandBox.Simulation.Application.Queries.ListPresets;
using AiSandBox.Simulation.Application.Queries.ListRecordingIds;
using AiSandBox.Simulation.Application.Queries.ListRecordings;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Application.Queries.ListSeriesIds;
using AiSandBox.Simulation.Application.Queries.ListTrainingIds;
using AiSandBox.Simulation.Application.Queries.ListTrainings;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Simulation as its module registers it, with a database in memory, a clock of the test, its brain and its trainer.
/// </summary>
internal sealed class SeriesTestHost : IAsyncDisposable
{
    private readonly ServiceProvider services;
    private readonly CancellationTokenSource stopping = new();
    private Task worker = Task.CompletedTask;

    /// <param name="processors">The number of logical processors.</param>
    /// <param name="before">A host that was stopped: this one starts with its database and its clock.</param>
    /// <param name="bufferBytes">The bytes of waiting recordings that start a save and pause the episodes.</param>
    /// <param name="decisions">Takes the place of <see cref="Brain"/>.</param>
    /// <param name="wrapRunner">Puts a runner of the test in front of the real one.</param>
    public SeriesTestHost(
        int processors = 12,
        SeriesTestHost? before = null,
        long bufferBytes = RecordingBuffer.DefaultBytes,
        IDecisionService? decisions = null,
        Func<IEpisodeRunner, IEpisodeRunner>? wrapRunner = null)
    {
        Watch = before?.Watch ?? new StateWatch();
        Clock = before?.Clock ?? new TestClock(Watch);
        Store = before?.Store ?? new InMemorySeriesStore(Watch);
        Brain = new SeriesBrain(Watch);
        Trainer = new TestTrainer(Watch);
        Models = new TestModelLoader(Watch);
        Log = new CollectingLog(Watch);
        var configuration = new TestConfiguration(Settings);
        services = new ServiceCollection()
            .AddSingleton<TimeProvider>(Clock)
            .AddSingleton(new ProcessorCount(processors))
            .AddSingleton(new RecordingBuffer(bufferBytes))
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton(decisions ?? Brain)
            .AddSingleton<ITrainer>(Trainer)
            .AddSingleton<IModelInputs>(new TestModelInputs())
            .AddSingleton<ITrainedModelLoader>(Models)
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Log))
            .AddSimulation(configuration)
            .AddSingleton<ISeriesUnitOfWorkFactory>(Store)
            .AddSingleton<IGetSeriesReader>(Store)
            .AddSingleton<IListSeriesReader>(Store)
            .AddSingleton<IListSeriesIdsReader>(Store)
            .AddSingleton<IGetSeriesResultsReader>(Store)
            .AddSingleton<IListRecordingsReader>(Store)
            .AddSingleton<IListRecordingIdsReader>(Store)
            .AddSingleton<IGetRecordingReader>(Store)
            .AddSingleton<IListPresetsReader>(Store)
            .AddSingleton<IGetTrainingReader>(Store)
            .AddSingleton<IListTrainingsReader>(Store)
            .AddSingleton<IListTrainingIdsReader>(Store)
            .AddSingleton<IGetTrainingPointsReader>(Store)
            .AddSingleton<IListModelsReader>(Store)
            .AddSingleton<IStartedTrainingReader>(Store)
            .AddSingleton<IModelToPlayReader>(Store)
            .AddSingleton<IStartedExperimentReader>(Store)
            .AddSingleton<IGetExperimentReader>(Store)
            .AddSingleton<IListExperimentsReader>(Store)
            .AddSingleton(provider =>
            {
                IEpisodeRunner real = ActivatorUtilities.CreateInstance<EpisodeRunner>(provider);
                return wrapRunner?.Invoke(real) ?? real;
            })
            .BuildServiceProvider();
    }

    public StateWatch Watch { get; }

    public TestClock Clock { get; }

    public InMemorySeriesStore Store { get; }

    public SeriesBrain Brain { get; }

    public TestTrainer Trainer { get; }

    public TestModelLoader Models { get; }

    public CollectingLog Log { get; }

    /// <summary>Keys as in <c>Series:Threads</c>. A change is read at the next start of a series.</summary>
    public Dictionary<string, string?> Settings { get; } = [];

    public void StartWorker() => worker = Task.Run(() => Get<IQueueWorker>().RunAsync(stopping.Token));

    /// <summary>Starts the worker and waits until commands are accepted. Only with an empty queue.</summary>
    public async Task StartReadyWorkerAsync()
    {
        StartWorker();
        await Clock.UntilTimerAsync(QueueWorker.IdleInterval);
    }

    /// <summary>Asks for a normal shutdown. When it returns, a run has got the request.</summary>
    public Task RequestShutdownAsync() => stopping.CancelAsync();

    /// <summary>A normal shutdown.</summary>
    public async Task StopWorkerAsync()
    {
        await RequestShutdownAsync();
        await worker.WaitAsync(StateWatch.HangLimit);
    }

    public Task<long> StartAsync(int episodes, long seed, int? threads = null, RecordingSettings? recording = null) =>
        StartAsync(new StartSeriesCommand(
            new SeriesSettings { Episodes = episodes, Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 },
            seed,
            threads,
            recording));

    public async Task<long> StartAsync(StartSeriesCommand command) => (await StartForAnswerAsync(command)).Id;

    public Task<StartedSeries> StartForAnswerAsync(StartSeriesCommand command)
    {
        Brain.Know(command.Seed, command.Settings.Episodes);
        return Limit(Get<IStartSeries>().ExecuteAsync(command, CancellationToken.None));
    }

    public async Task<long> StartTrainingAsync(StartTrainingCommand command) =>
        (await StartTrainingForAnswerAsync(command)).Id;

    public Task<StartedTraining> StartTrainingForAnswerAsync(StartTrainingCommand command) =>
        Limit(Get<IStartTraining>().ExecuteAsync(command, CancellationToken.None));

    public Task RenameTrainingAsync(long id, string name) =>
        Limit(Get<IRenameTraining>().ExecuteAsync(id, name, CancellationToken.None));

    public Task CancelTrainingAsync(long id) => Limit(Get<ICancelTraining>().ExecuteAsync(id, CancellationToken.None));

    public Task<StartedExperiment> StartExperimentAsync(StartExperimentCommand command) =>
        Limit(Get<IStartExperiment>().ExecuteAsync(command, CancellationToken.None));

    public Task StopExperimentAsync(long id) => Limit(Get<IStopExperiment>().ExecuteAsync(id, CancellationToken.None));

    public Task DeleteExperimentAsync(long id) => Limit(Get<IDeleteExperiment>().ExecuteAsync(id, CancellationToken.None));

    public Task<ExperimentProgress> GetExperimentAsync(long id) =>
        Limit(Get<IGetExperiment>().ExecuteAsync(id, CancellationToken.None));

    public Task<ExperimentList> ListExperimentsAsync(int skip = 0, int take = 100) =>
        Limit(Get<IListExperiments>().ExecuteAsync(skip, take, CancellationToken.None));

    public Task<TrainingProgress> GetTrainingAsync(long id) =>
        Limit(Get<IGetTraining>().ExecuteAsync(id, CancellationToken.None));

    public Task<TrainingList> ListTrainingsAsync(int skip = 0, int take = 100) =>
        Limit(Get<IListTrainings>().ExecuteAsync(skip, take, CancellationToken.None));

    public Task<IReadOnlyList<TrainingPointFigures>> GetPointsAsync(long id, int after = 0) =>
        Limit(Get<IGetTrainingPoints>().ExecuteAsync(id, after, CancellationToken.None));

    public Task<IReadOnlyList<ModelSummary>> ListModelsAsync() =>
        Limit(Get<IListModels>().ExecuteAsync(CancellationToken.None));

    public Task StopAsync(long id) => Limit(Get<IStopSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task StopAllAsync() => Limit(Get<IStopAllSeries>().ExecuteAsync(CancellationToken.None));

    public Task ResumeAsync(long id, int? threads = null) =>
        Limit(Get<IResumeSeries>().ExecuteAsync(id, threads, CancellationToken.None));

    public Task CancelAsync(long id) => Limit(Get<ICancelSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task DeleteRecordingsAsync(long id) =>
        Limit(Get<IDeleteRecordings>().ExecuteAsync(id, CancellationToken.None));

    public Task DeleteRecordingAsync(long id, int episode) =>
        Limit(Get<IDeleteRecording>().ExecuteAsync(id, episode, CancellationToken.None));

    public Task<SeriesProgress> GetAsync(long id) =>
        Limit(Get<IGetSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task<SeriesList> ListAsync(SeriesFilter filter, int skip = 0, int take = 100) =>
        Limit(Get<IListSeries>().ExecuteAsync(filter, skip, take, CancellationToken.None));

    public Task<SeriesResults> GetResultsAsync(long id) =>
        Limit(Get<IGetSeriesResults>().ExecuteAsync(id, CancellationToken.None));

    public Task<Recording> GetRecordingAsync(long id, int episode) =>
        Limit(Get<IGetRecording>().ExecuteAsync(id, episode, CancellationToken.None));

    public Task<RecordingList> ListRecordingsAsync(long id, int skip, int take) =>
        Limit(Get<IListRecordings>().ExecuteAsync(id, skip, take, CancellationToken.None));

    public Task<StepPage> GetRecordingStepsAsync(long id, int episode, int from = 1, int take = 100) =>
        Limit(Get<IGetRecordingSteps>().ExecuteAsync(
            id, episode, new StepRange { From = from, Take = take }, CancellationToken.None));

    public Task<ViewedState> GetRecordingStateAsync(long id, int episode, int step) =>
        Limit(Get<IGetRecordingState>().ExecuteAsync(new RecordingStep(id, episode, step), CancellationToken.None));

    public Task<IReadOnlyList<Preset>> ListPresetsAsync() => Limit(Get<IListPresets>().ExecuteAsync(CancellationToken.None));

    public async Task<long> SavePresetAsync(string name, PresetSettings? settings = null) =>
        (await SavePresetForAnswerAsync(name, settings ?? new PresetSettings())).Id;

    public Task<AddedPreset> SavePresetForAnswerAsync(string name, PresetSettings settings, bool useRadiusOfModel = false) =>
        Limit(Get<ISavePreset>().ExecuteAsync(
            name, settings, useRadiusOfModel, useRadiusOfModel, CancellationToken.None));

    public Task DeletePresetAsync(long id) => Limit(Get<IDeletePreset>().ExecuteAsync(id, CancellationToken.None));

    /// <summary>Without a model: this needs no database, so it never waits.</summary>
    public Guid StartLiveRun(LiveRunSettings settings, long seed)
    {
        Assert.IsNull(settings.ModelId ?? settings.Enemies.ModelId);
        var start = StartLiveRunAsync(settings, seed);
        Assert.IsTrue(start.IsCompleted);
        return start.GetAwaiter().GetResult();
    }

    public Task<Guid> StartLiveRunAsync(LiveRunSettings settings, long seed, bool useRadiusOfModel = false)
    {
        Brain.Know(seed, episodes: 1);
        return Limit(Get<IStartLiveRun>().ExecuteAsync(
            settings, seed, useRadiusOfModel, useRadiusOfModel, CancellationToken.None));
    }

    public Task StopLiveRunAsync(Guid id, CancellationToken cancellationToken = default) =>
        Limit(Get<IStopLiveRun>().ExecuteAsync(id, cancellationToken));

    public Task CancelLiveRunAsync(Guid id, CancellationToken cancellationToken = default) =>
        Limit(Get<ICancelLiveRun>().ExecuteAsync(id, cancellationToken));

    public Task<StartedSeries> SaveLiveRunAsync(Guid id) => Limit(Get<ISaveLiveRun>().ExecuteAsync(id, CancellationToken.None));

    public Task ShutDownLiveRunAsync() => Limit(Get<ILiveRunShutdown>().ExecuteAsync(CancellationToken.None));

    public LiveRun GetLiveRun(Guid id) => Get<IGetLiveRun>().Execute(id);

    public LiveRun? GetCurrentLiveRun() => Get<IGetLiveRun>().ExecuteForCurrent();

    public StepPage GetLiveRunSteps(Guid id, int from = 1, int take = 100) =>
        Get<IGetLiveRunSteps>().Execute(id, new StepRange { From = from, Take = take });

    public ViewedState GetLiveRunState(Guid id, int step) => Get<IGetLiveRunState>().Execute(id, step);

    /// <summary>What Host keeps of a live run, for the counter of the calculated views.</summary>
    public ViewedEpisode? FindLiveRunEpisode(Guid id) => Get<LiveRunKeeper>().FindEpisode(id);

    public int GetDefaultThreads() => Get<IGetDefaultThreads>().Execute();

    /// <summary>Waits until the live run has ended. This reads it.</summary>
    public async Task<LiveRun> UntilLiveRunEndedAsync(Guid id)
    {
        await Watch.UntilAsync(() => GetLiveRun(id).State != LiveRunState.Running, "the live run has ended");
        return GetLiveRun(id);
    }

    /// <summary>Exactly these episodes are saved, each with the result that it must have.</summary>
    public void AssertResults(long id, IEnumerable<int> numbers) => CollectionAssert.AreEqual(
        numbers.Select(number => (number, SeriesBrain.GetOutcome(number), 1, 1, 0)).ToList(),
        Store.GetResults(id)
            .Select(result => (result.Number, result.Outcome, result.Turns, result.Steps, result.BlockedSteps))
            .ToList());

    public async ValueTask DisposeAsync()
    {
        await StopWorkerAsync();
        await services.DisposeAsync();
        stopping.Dispose();
    }

    private T Get<T>()
        where T : notnull => services.GetRequiredService<T>();

    private static Task<T> Limit<T>(Task<T> command) => command.WaitAsync(StateWatch.HangLimit);

    private static Task Limit(Task command) => command.WaitAsync(StateWatch.HangLimit);
}
