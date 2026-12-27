using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListSeriesIds;

internal sealed class ListSeriesIdsHandler(IListSeriesIdsReader reader, SeriesDatabase database) : IListSeriesIds
{
    public Task<IReadOnlyList<ListedSeries>> ExecuteAsync(SeriesFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return database.ReadAsync(token => reader.ListSeriesIdsAsync(filter, token), cancellationToken);
    }
}
