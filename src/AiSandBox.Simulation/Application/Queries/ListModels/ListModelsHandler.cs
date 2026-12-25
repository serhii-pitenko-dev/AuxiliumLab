using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListModels;

internal sealed class ListModelsHandler(IListModelsReader reader, SeriesDatabase database) : IListModels
{
    public Task<IReadOnlyList<ModelSummary>> ExecuteAsync(CancellationToken cancellationToken) =>
        database.ReadAsync(reader.ListModelsAsync, cancellationToken);
}
