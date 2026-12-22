namespace AiSandBox.Simulation.Contracts;

public interface IGetSeriesResults
{
    /// <summary>Returns the progress of one series with the totals of its saved results, all from the same moment.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<SeriesResults> ExecuteAsync(long seriesId, CancellationToken cancellationToken);
}
