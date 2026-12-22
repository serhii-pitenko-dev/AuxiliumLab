using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetSeries;

internal sealed class GetSeriesHandler(IGetSeriesReader reader, SeriesDatabase database) : IGetSeries
{
    public async Task<SeriesProgress> ExecuteAsync(long id, CancellationToken cancellationToken)
    {
        var series = await database.ReadAsync(token => reader.FindAsync(id, token), cancellationToken);
        return series?.ToProgress() ?? throw new SeriesNotFoundException(id);
    }
}
