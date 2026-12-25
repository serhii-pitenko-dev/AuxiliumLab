using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The rules for a trained model that is chosen as the brain of a live run, a series or a preset.</summary>
internal static class ModelChoice
{
    /// <exception cref="InvalidEpisodeSetupException">A model without its brain, or the brain without a model.</exception>
    public static void Check(BrainKind brain, long? modelId)
    {
        if ((brain == BrainKind.TrainedModel) != (modelId is not null))
        {
            throw new InvalidEpisodeSetupException(
                nameof(SeriesSettings.ModelId),
                $"ModelId must be given exactly with the brain {BrainKind.TrainedModel}, but the brain is {brain}.");
        }
    }

    /// <summary>The radius to play with: always the one of the model.</summary>
    /// <param name="modelId">The chosen model.</param>
    /// <param name="modelRadius">The one that it was trained with. Null when there is no such model that can be chosen.</param>
    /// <param name="givenRadius">The one of the request. Null when it had none.</param>
    /// <exception cref="InvalidEpisodeSetupException">The model cannot be chosen, or it has another radius.</exception>
    public static int GetVisionRadius(long modelId, int? modelRadius, int? givenRadius)
    {
        if (modelRadius is not { } radius)
        {
            throw new InvalidEpisodeSetupException(
                nameof(SeriesSettings.ModelId), $"ModelId is {modelId}, but there is no such model that can be chosen.");
        }

        return givenRadius is null || givenRadius == radius
            ? radius
            : throw new InvalidEpisodeSetupException(
                nameof(SeriesSettings.VisionRadius),
                $"VisionRadius is {givenRadius}, but the model was trained with {radius}.");
    }
}
