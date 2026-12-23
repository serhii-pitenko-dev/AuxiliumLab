namespace AiSandBox.Simulation.Contracts;

public interface ICancelLiveRun
{
    /// <summary>
    /// Forgets the live run, whatever its state is. One that is running is ended first; returns after that end. A series that
    /// was saved from it stays.
    /// </summary>
    /// <param name="cancellationToken">Ends only the waiting: the live run is forgotten all the same.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    Task ExecuteAsync(Guid id, CancellationToken cancellationToken);
}
