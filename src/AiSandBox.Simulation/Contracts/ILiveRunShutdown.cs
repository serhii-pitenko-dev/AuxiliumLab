namespace AiSandBox.Simulation.Contracts;

/// <summary>For the shutdown of Host.</summary>
public interface ILiveRunShutdown
{
    /// <summary>Cancels the live run, if one is running, and waits for its end. No other one can be started after it.</summary>
    /// <param name="cancellationToken">Ends only the waiting.</param>
    Task ExecuteAsync(CancellationToken cancellationToken);
}
