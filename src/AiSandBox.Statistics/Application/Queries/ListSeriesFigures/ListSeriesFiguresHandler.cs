using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Statistics.Application.Queries.ListSeriesFigures;

internal sealed class ListSeriesFiguresHandler(IListSeries listSeries, IGetSeriesResults getSeriesResults)
    : IListSeriesFigures
{
    private static readonly SeriesFilter Completed = new() { States = [SeriesState.Completed] };

    public async Task<SeriesFiguresList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken)
    {
        while (true)
        {
            var page = await listSeries.ExecuteAsync(Completed, skip, take, cancellationToken);
            try
            {
                return new SeriesFiguresList(await GetFiguresAsync(page.Items, cancellationToken), page.Total);
            }
            catch (SeriesNotFoundException)
            {
                // Cancelled since the page was read, which then has another item and another total. This ends: every
                // further round needs one more cancelled series.
            }
        }
    }

    private async Task<IReadOnlyList<SeriesFigures>> GetFiguresAsync(
        IReadOnlyList<SeriesProgress> page, CancellationToken cancellationToken)
    {
        var figures = new List<SeriesFigures>(page.Count);
        foreach (var series in page)
        {
            figures.Add(FiguresCalculator.Calculate(await getSeriesResults.ExecuteAsync(series.Id, cancellationToken)));
        }

        return figures;
    }
}
