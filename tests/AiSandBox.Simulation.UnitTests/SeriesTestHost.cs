using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Queries.GetRecording;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.GetSeriesResults;
using AiSandBox.Simulation.Application.Queries.ListPresets;
using AiSandBox.Simulation.Application.Queries.ListRecordings;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Simulation as its module registers it, with a database in memory, a clock of the test and its brain.</summary>
internal sealed class SeriesTestHost : IAsyncDisposable
{
    private readonly ServiceProvider services;
    private readonly CancellationTokenSource stopping = new();
    private Task worker = Task.CompletedTask;

    /// <param name="processors">The number of logical processors.</param>
    /// <param name="before">A host that was stopped: this one starts with its database and its clock.</param>
    /// <param name="bufferBytes">The bytes of waiting recordings that start a save and pause the episodes.</param>
    public SeriesTestHost(
        int processors = 12, SeriesTestHost? before = null, long bufferBytes = RecordingBuffer.DefaultBytes)
    {
        Watch = before?.Watch ?? new StateWatch();
        Clock = before?.Clock ?? new TestClock(Watch);
        Store = before?.Store ?? new InMemorySeriesStore(Watch);
        Brain = new SeriesBrain(Watch);
        Log = new CollectingLog(Watch);
        var configuration = new TestConfiguration(Settings);
        services = new ServiceCollection()
            .AddSingleton<TimeProvider>(Clock)
            .AddSingleton(new ProcessorCount(processors))
            .AddSingleton(new RecordingBuffer(bufferBytes))
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<IDecisionService>(Brain)
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Log))
            .AddSimulation(configuration)
            .AddSingleton<ISeriesUnitOfWorkFactory>(Store)
            .AddSingleton<IGetSeriesReader>(Store)
            .AddSingleton<IListSeriesReader>(Store)
            .AddSingleton<IGetSeriesResultsReader>(Store)
            .AddSingleton<IListRecordingsReader>(Store)
            .AddSingleton<IGetRecordingReader>(Store)
            .AddSingleton<IListPresetsReader>(Store)
            .BuildServiceProvider();
    }

    public StateWatch Watch { get; }

    public TestClock Clock { get; }

    public InMemorySeriesStore Store { get; }

    public SeriesBrain Brain { get; }

    public CollectingLog Log { get; }

    /// <summary>Keys as in <c>Series:Threads</c>. A change is read at the next start of a series.</summary>
    public Dictionary<string, string?> Settings { get; } = [];

    public void StartWorker() => worker = Task.Run(() => Get<ISeriesWorker>().RunAsync(stopping.Token));

    /// <summary>Starts the worker and waits until commands are accepted. Only with an empty queue.</summary>
    public async Task StartReadyWorkerAsync()
    {
        StartWorker();
        await Clock.UntilTimerAsync(SeriesWorker.IdleInterval);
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

    public Task StopAsync(long id) => Limit(Get<IStopSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task StopAllAsync() => Limit(Get<IStopAllSeries>().ExecuteAsync(CancellationToken.None));

    public Task ResumeAsync(long id, int? threads = null) =>
        Limit(Get<IResumeSeries>().ExecuteAsync(id, threads, CancellationToken.None));

    public Task CancelAsync(long id) => Limit(Get<ICancelSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task DeleteRecordingsAsync(long id) =>
        Limit(Get<IDeleteRecordings>().ExecuteAsync(id, CancellationToken.None));

    public Task<SeriesProgress> GetAsync(long id) =>
        Limit(Get<IGetSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task<SeriesResults> GetResultsAsync(long id) =>
        Limit(Get<IGetSeriesResults>().ExecuteAsync(id, CancellationToken.None));

    public Task<Recording> GetRecordingAsync(long id, int episode) =>
        Limit(Get<IGetRecording>().ExecuteAsync(id, episode, CancellationToken.None));

    public Task<RecordingList> ListRecordingsAsync(long id, int skip, int take) =>
        Limit(Get<IListRecordings>().ExecuteAsync(id, skip, take, CancellationToken.None));

    public Task<StepPage> GetRecordingStepsAsync(long id, int episode, int from = 1, int take = 100) =>
        Limit(Get<IGetRecordingSteps>().ExecuteAsync(id, episode, from, take, CancellationToken.None));

    public Task<WorldState> GetRecordingStateAsync(long id, int episode, int step) =>
        Limit(Get<IGetRecordingState>().ExecuteAsync(new RecordingStep(id, episode, step), CancellationToken.None));

    public Task<IReadOnlyList<Preset>> ListPresetsAsync() => Limit(Get<IListPresets>().ExecuteAsync(CancellationToken.None));

    public Task<long> SavePresetAsync(string name, PresetSettings? settings = null) =>
        Limit(Get<ISavePreset>().ExecuteAsync(name, settings ?? new PresetSettings(), CancellationToken.None));

    public Task DeletePresetAsync(long id) => Limit(Get<IDeletePreset>().ExecuteAsync(id, CancellationToken.None));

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
