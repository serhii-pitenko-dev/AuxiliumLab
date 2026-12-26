using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListModels;

internal interface IListModelsReader
{
    /// <summary>The highest id first, of a training the hero before the enemies.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<ModelSummary>> ListModelsAsync(CancellationToken cancellationToken);
}
