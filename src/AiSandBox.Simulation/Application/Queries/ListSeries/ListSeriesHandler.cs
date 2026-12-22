using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListSeries;

internal sealed class ListSeriesHandler(IListSeriesReader reader, SeriesDatabase database) : IListSeries
{
    public async Task<IReadOnlyList<SeriesProgress>> ExecuteAsync(
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var page = await database.ReadAsync(token => reader.ListAsync(skip, take, token), cancellationToken);
        return [.. page.Select(series => series.ToProgress())];
    }
}
