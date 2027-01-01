using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>Models of an experiment cannot be deleted yet, so nothing of it was deleted.</summary>
/// <param name="variants">Those whose models are used, in their order.</param>
public sealed class ExperimentInUseException(long id, IReadOnlyList<VariantInUse> variants)
    : AppException(
        ErrorCodes.ExperimentInUse,
        $"Models of experiment {id} are used, those of the variants {string.Join(", ", variants.Select(item => item.Variant))}.")
{
    public IReadOnlyList<VariantInUse> Variants { get; } = variants;
}

/// <summary>A training of an experiment and everything that uses its model, as in <see cref="ModelInUseException"/>.</summary>
/// <param name="Variant">Its number in the experiment.</param>
/// <param name="Name">Of the training.</param>
public sealed record VariantInUse(
    long TrainingId,
    int Variant,
    string Name,
    IReadOnlyList<long> SeriesIds,
    IReadOnlyList<string> PresetNames,
    IReadOnlyList<string> TrainingNames);
