namespace AiSandBox.Simulation.Contracts;

public interface IStopSeries
{
    /// <summary>Stops a queued, running or interrupted series and keeps its results. Returns when it is done.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="SeriesStateException">The state of the series does not allow it.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long id, CancellationToken cancellationToken);
}
