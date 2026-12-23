using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListSeries;

internal sealed class ListSeriesHandler(IListSeriesReader reader, SeriesDatabase database) : IListSeries
{
    public async Task<SeriesList> ExecuteAsync(
        SeriesFilter filter, int skip, int take, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        var page = await database.ReadAsync(token => reader.ListAsync(filter, skip, take, token), cancellationToken);
        return new SeriesList([.. page.Items.Select(series => series.ToProgress())], page.Total);
    }
}
