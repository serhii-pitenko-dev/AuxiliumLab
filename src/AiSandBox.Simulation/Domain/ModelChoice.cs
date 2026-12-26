using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The rules for a trained model that is chosen as the brain of a side: of a live run, a series, a preset or the opponent in a
/// training. The names of the settings are the same in all of them.
/// </summary>
internal static class ModelChoice
{
    /// <summary>Of both sides.</summary>
    /// <exception cref="InvalidEpisodeSetupException">A model without its brain, or the brain without a model.</exception>
    public static void Check(BrainKind heroBrain, long? heroModelId, EnemySettings enemies)
    {
        Check(ActorSide.Hero, heroBrain, heroModelId);
        Check(ActorSide.Enemy, enemies.Brain, enemies.ModelId);
    }

    /// <param name="brain">Null when the side has none.</param>
    /// <exception cref="InvalidEpisodeSetupException">A model without its brain, or the brain without a model.</exception>
    public static void Check(ActorSide side, BrainKind? brain, long? modelId)
    {
        if ((brain == BrainKind.TrainedModel) != (modelId is not null))
        {
            var setting = GetSetting(side, nameof(SeriesSettings.ModelId));
            throw new InvalidEpisodeSetupException(
                setting,
                $"{setting} must be given exactly with the brain {BrainKind.TrainedModel}, but "
                + (brain is null ? "there is no brain." : $"the brain is {brain}."));
        }
    }

    /// <summary>The radius to play with: always the one of the model.</summary>
    /// <param name="side">The one that the model shall play.</param>
    /// <param name="modelId">The chosen model.</param>
    /// <param name="modelRadius">
    /// The one that it was trained with. Null when there is no such model of this side that can be chosen.
    /// </param>
    /// <param name="givenRadius">The one of the request. Null when it had none.</param>
    /// <exception cref="InvalidEpisodeSetupException">The model cannot be chosen, or it has another radius.</exception>
    public static int GetVisionRadius(ActorSide side, long modelId, int? modelRadius, int? givenRadius)
    {
        if (modelRadius is not { } radius)
        {
            var model = GetSetting(side, nameof(SeriesSettings.ModelId));
            throw new InvalidEpisodeSetupException(
                model, $"{model} is {modelId}, but there is no such model that can be chosen for this side.");
        }

        var setting = GetSetting(side, nameof(SeriesSettings.VisionRadius));
        return givenRadius is null || givenRadius == radius
            ? radius
            : throw new InvalidEpisodeSetupException(
                setting, $"{setting} is {givenRadius}, but the model was trained with {radius}.");
    }

    private static string GetSetting(ActorSide side, string name) =>
        side == ActorSide.Hero ? name : $"{nameof(SeriesSettings.Enemies)}.{name}";
}
