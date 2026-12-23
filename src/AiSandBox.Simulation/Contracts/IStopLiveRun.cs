namespace AiSandBox.Simulation.Contracts;

public interface IStopLiveRun
{
    /// <summary>Stops the live run. Returns when it has ended and no step is added any more; its steps are kept.</summary>
    /// <param name="cancellationToken">Ends only the waiting.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    /// <exception cref="LiveRunStateException">It is not running, or it has ended in another way before it was stopped.</exception>
    Task ExecuteAsync(Guid id, CancellationToken cancellationToken);
}
