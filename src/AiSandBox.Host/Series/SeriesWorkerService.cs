using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>Runs the worker of the series as long as Host runs. Does not delay the start of Host.</summary>
internal sealed class SeriesWorkerService(ISeriesWorker worker) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => worker.RunAsync(stoppingToken);
}
