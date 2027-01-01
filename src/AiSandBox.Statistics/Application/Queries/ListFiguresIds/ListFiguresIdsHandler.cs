using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Statistics.Application.Queries.ListFiguresIds;

internal sealed class ListFiguresIdsHandler(IListSeriesIds listSeriesIds) : IListFiguresIds
{
    public Task<IReadOnlyList<ListedSeries>> ExecuteAsync(CancellationToken cancellationToken) =>
        listSeriesIds.ExecuteAsync(FiguresFilter.Completed, cancellationToken);
}
