using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetTraining;

internal interface IGetTrainingReader
{
    /// <summary>Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<SavedTraining?> FindAsync(long id, CancellationToken cancellationToken);
}
