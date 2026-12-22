namespace AiSandBox.Simulation.Contracts;

public interface IGetSeries
{
    /// <summary>Returns the saved progress of one series.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<SeriesProgress> ExecuteAsync(long id, CancellationToken cancellationToken);
}
