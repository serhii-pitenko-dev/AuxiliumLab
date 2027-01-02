namespace AiSandBox.Api.Dtos;

/// <summary>The state of an experiment and the counts of its trainings.</summary>
/// <param name="State">
/// Queued: all that are left wait. Ended: none waits or runs. Running: all others, also in the moment between two variants.
/// </param>
/// <param name="Variants">The number at the start.</param>
/// <param name="Left">Those that were not deleted.</param>
/// <param name="Ended">Completed or failed, of those that are left.</param>
/// <param name="Failed">Of those that have ended.</param>
/// <param name="Deleted">Variants - Left.</param>
public sealed record ExperimentStatusDto(string State, int Variants, int Left, int Ended, int Failed, int Deleted);
