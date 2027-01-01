using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The experiment was deleted except for the training that had run.</summary>
/// <param name="left">The only training that is left, and what uses its model.</param>
public sealed class ExperimentPartlyDeletedException(long id, VariantInUse left)
    : AppException(
        ErrorCodes.ExperimentPartlyDeleted,
        $"Experiment {id} was deleted except for variant {left.Variant}: it has ended by itself, and its model is used by now.")
{
    public VariantInUse Left { get; } = left;
}
