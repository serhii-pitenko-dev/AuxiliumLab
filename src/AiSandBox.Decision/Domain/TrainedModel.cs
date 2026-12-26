using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>A model that has been checked. Thread-safe, except <see cref="Dispose"/>.</summary>
internal sealed class TrainedModel(IModelEvaluator evaluator, int visionRadius, int inputVersion) : ITrainedModel
{
    public int VisionRadius => visionRadius;

    /// <summary>One of <see cref="ModelInputVersion"/>.</summary>
    public int InputVersion => inputVersion;

    /// <exception cref="InvalidDecisionException">The model gives numbers that are not finite.</exception>
    public void Evaluate(ReadOnlySpan<float> input, Span<float> logits)
    {
        evaluator.Evaluate(input, logits);
        if (!AreFinite(logits))
        {
            throw new InvalidDecisionException("The model gave numbers that are not finite.");
        }
    }

    public static bool AreFinite(ReadOnlySpan<float> numbers)
    {
        foreach (var number in numbers)
        {
            if (!float.IsFinite(number))
            {
                return false;
            }
        }

        return true;
    }

    public void Dispose() => evaluator.Dispose();
}
