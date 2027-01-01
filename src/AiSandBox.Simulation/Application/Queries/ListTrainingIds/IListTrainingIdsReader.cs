using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListTrainingIds;

internal interface IListTrainingIdsReader
{
    /// <summary>The highest id first. One statement, so everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<ListedTraining>> ListTrainingIdsAsync(CancellationToken cancellationToken);
}
