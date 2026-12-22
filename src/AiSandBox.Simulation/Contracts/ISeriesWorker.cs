namespace AiSandBox.Simulation.Contracts;

/// <summary>Runs the queued series one after another.</summary>
public interface ISeriesWorker
{
    /// <summary>
    /// Runs until <paramref name="stoppingToken"/> is cancelled. Then the running episodes are cancelled and the finished
    /// results are saved before the task ends.
    /// </summary>
    Task RunAsync(CancellationToken stoppingToken);
}
