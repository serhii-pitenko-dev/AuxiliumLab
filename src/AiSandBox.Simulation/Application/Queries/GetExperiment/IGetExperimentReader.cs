using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetExperiment;

internal interface IGetExperimentReader
{
    /// <summary>Everything is from the same moment.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<SavedExperiment?> FindAsync(long id, CancellationToken cancellationToken);
}

/// <param name="VariantCount">At the start.</param>
/// <param name="Trainings">Those that are left, in the order of their numbers.</param>
internal sealed record SavedExperiment(
    long Id,
    string Name,
    int VariantCount,
    IReadOnlyList<VaryingSetting> VaryingSettings,
    DateTimeOffset Created,
    IReadOnlyList<SavedTraining> Trainings);
