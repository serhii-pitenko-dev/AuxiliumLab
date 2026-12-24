using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListModels;

internal interface IListModelsReader
{
    /// <summary>The highest id first.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<ModelSummary>> ListModelsAsync(CancellationToken cancellationToken);
}
