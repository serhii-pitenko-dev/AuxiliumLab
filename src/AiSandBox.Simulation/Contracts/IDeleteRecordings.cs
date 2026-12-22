namespace AiSandBox.Simulation.Contracts;

public interface IDeleteRecordings
{
    /// <summary>
    /// Deletes all recordings of a series and keeps its results. Without recordings it changes nothing. Returns when it is
    /// done.
    /// </summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="SeriesStateException">The series is running.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long seriesId, CancellationToken cancellationToken);
}
