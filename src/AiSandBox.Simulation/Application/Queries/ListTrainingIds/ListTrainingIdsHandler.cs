using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListTrainingIds;

internal sealed class ListTrainingIdsHandler(IListTrainingIdsReader reader, SeriesDatabase database) : IListTrainingIds
{
    public Task<IReadOnlyList<ListedTraining>> ExecuteAsync(CancellationToken cancellationToken) =>
        database.ReadAsync(reader.ListTrainingIdsAsync, cancellationToken);
}
