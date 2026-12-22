using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Contracts;

public interface ICompareSeries
{
    /// <summary>
    /// Returns the figures of the series in the given order. Everything about one series is from the same moment; two
    /// series can be from different moments.
    /// </summary>
    /// <param name="seriesIds">Different ids, as many as <see cref="StatisticsLimits"/> allows.</param>
    /// <param name="cancellationToken">Ends the query.</param>
    /// <exception cref="SeriesNotFoundException">One of the series does not exist.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<SeriesComparison> ExecuteAsync(IReadOnlyList<long> seriesIds, CancellationToken cancellationToken);
}
