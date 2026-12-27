using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListSeriesIds;

internal interface IListSeriesIdsReader
{
    /// <summary>The highest id first. One statement, so everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<ListedSeries>> ListSeriesIdsAsync(SeriesFilter filter, CancellationToken cancellationToken);
}
