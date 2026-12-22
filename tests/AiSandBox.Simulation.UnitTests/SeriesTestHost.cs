using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.ListSeries;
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
    public SeriesTestHost(int processors = 12, SeriesTestHost? before = null)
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
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<IDecisionService>(Brain)
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Log))
            .AddSimulation(configuration)
            .AddSingleton<ISeriesUnitOfWorkFactory>(Store)
            .AddSingleton<IGetSeriesReader>(Store)
            .AddSingleton<IListSeriesReader>(Store)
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

    public Task<long> StartAsync(int episodes, long seed, int? threads = null)
    {
        Brain.Know(seed, episodes);
        var settings = new SeriesSettings { Episodes = episodes, Map = SeriesBrain.Map, MaxTurns = 1, ActorSpeed = 1 };
        return Limit(Get<IStartSeries>().ExecuteAsync(
            new StartSeriesCommand(settings, seed, threads), CancellationToken.None));
    }

    public Task StopAsync(long id) => Limit(Get<IStopSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task StopAllAsync() => Limit(Get<IStopAllSeries>().ExecuteAsync(CancellationToken.None));

    public Task ResumeAsync(long id, int? threads = null) =>
        Limit(Get<IResumeSeries>().ExecuteAsync(id, threads, CancellationToken.None));

    public Task CancelAsync(long id) => Limit(Get<ICancelSeries>().ExecuteAsync(id, CancellationToken.None));

    public Task<SeriesProgress> GetAsync(long id) =>
        Limit(Get<IGetSeries>().ExecuteAsync(id, CancellationToken.None));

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
