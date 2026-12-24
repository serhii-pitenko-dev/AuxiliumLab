namespace AiSandBox.Simulation.Contracts;

/// <summary>Runs the queued series and trainings one after another.</summary>
public interface IQueueWorker
{
    /// <summary>
    /// Runs until <paramref name="stoppingToken"/> is cancelled. Then the running episodes are cancelled and the finished
    /// results of a series are saved before the task ends.
    /// </summary>
    Task RunAsync(CancellationToken stoppingToken);
}
