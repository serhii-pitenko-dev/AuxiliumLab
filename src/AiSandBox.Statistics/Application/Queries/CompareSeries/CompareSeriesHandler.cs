using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Statistics.Application.Queries.CompareSeries;

internal sealed class CompareSeriesHandler(IGetSeriesResults getSeriesResults) : ICompareSeries
{
    public async Task<SeriesComparison> ExecuteAsync(IReadOnlyList<long> seriesIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(seriesIds);
        var series = new List<SeriesResults>(seriesIds.Count);
        foreach (var id in seriesIds)
        {
            series.Add(await getSeriesResults.ExecuteAsync(id, cancellationToken));
        }

        return new SeriesComparison(SameConditions.AreMet(series), [.. series.Select(FiguresCalculator.Calculate)]);
    }
}
