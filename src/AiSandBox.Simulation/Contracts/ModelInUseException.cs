using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The model of a training cannot be deleted yet.</summary>
/// <param name="seriesIds">The series with it that have not ended, in the order of their ids.</param>
/// <param name="presetNames">The presets with it, in the order of their names.</param>
public sealed class ModelInUseException(long id, IReadOnlyList<long> seriesIds, IReadOnlyList<string> presetNames)
    : AppException(
        ErrorCodes.ModelInUse,
        $"The model of training {id} is used by {seriesIds.Count} series that have not ended and {presetNames.Count} presets.")
{
    public IReadOnlyList<long> SeriesIds { get; } = seriesIds;

    public IReadOnlyList<string> PresetNames { get; } = presetNames;
}
