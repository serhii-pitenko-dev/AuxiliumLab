namespace AiSandBox.Simulation.Contracts;

public interface ICancelSeries
{
    /// <summary>
    /// Deletes a series with all its results and recordings, whatever its state is. Returns when it is done.
    /// </summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long id, CancellationToken cancellationToken);
}
