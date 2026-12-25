using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListTrainings;

internal interface IListTrainingsReader
{
    /// <summary>The highest id first. Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<SavedTrainingsPage> ListAsync(int skip, int take, CancellationToken cancellationToken);
}

/// <param name="Total">The number of all trainings.</param>
internal sealed record SavedTrainingsPage(IReadOnlyList<SavedTraining> Items, int Total);
