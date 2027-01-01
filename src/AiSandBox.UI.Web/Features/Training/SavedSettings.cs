using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training;

/// <summary>The value of a setting that can vary, as a training was started with it.</summary>
internal static class SavedSettings
{
    /// <param name="training">As the API returns it.</param>
    /// <param name="setting">One of <see cref="VaryingSettings"/>.</param>
    /// <returns>Null for a brain, for a setting without a meaning in this training, and for one that is not known.</returns>
    public static decimal? GetNumber(TrainingDto training, string setting) => setting switch
    {
        VaryingSettings.BlockSharePercent => training.BlockSharePercent,
        VaryingSettings.ActorSpeed => training.ActorSpeed,
        VaryingSettings.VisionRadius => training.VisionRadius,
        VaryingSettings.ThresholdPercent => training.ThresholdPercent,
        VaryingSettings.LearningsPerPhase => training.LearningsPerPhase,
        VaryingSettings.ExitReward => training.ExitReward,
        VaryingSettings.CaughtPenalty => training.CaughtPenalty,
        VaryingSettings.Penalty => training.Penalty,
        VaryingSettings.WallPenalty => training.WallPenalty,
        VaryingSettings.EnemyValue => training.Enemies.Value ?? training.Enemies.Count,
        VaryingSettings.EnemyDistance => training.Enemies.Distance,
        VaryingSettings.EnemySpeed => training.Enemies.Speed,
        VaryingSettings.EnemyVisionRadius => training.Enemies.VisionRadius,
        VaryingSettings.EnemyCatchReward => training.EnemyRewards?.CatchReward,
        VaryingSettings.EnemyCatchBonus => training.EnemyRewards?.CatchBonus,
        VaryingSettings.EnemyExitPenalty => training.EnemyRewards?.ExitPenalty,
        VaryingSettings.EnemyPenalty => training.EnemyRewards?.Penalty,
        VaryingSettings.EnemyWallPenalty => training.EnemyRewards?.WallPenalty,
        _ => null,
    };

    /// <summary>Null when this side learns.</summary>
    /// <param name="training">As the API returns it.</param>
    /// <param name="side">One of <see cref="ActorSides"/>.</param>
    public static SavedBrain? GetBrain(TrainingDto training, string side)
    {
        var brain = side == ActorSides.Hero
            ? new SavedBrain(training.Brain, training.ModelId, training.ModelName, training.ModelDeleted, training.VisionRadius)
            : new SavedBrain(
                training.Enemies.Brain, training.Enemies.ModelId, training.Enemies.ModelName, training.Enemies.ModelDeleted,
                training.Enemies.VisionRadius);
        return brain.Brain is null ? null : brain;
    }

    /// <summary>In words, without the name of the setting. A dash when it has no value.</summary>
    /// <inheritdoc cref="GetNumber"/>
    public static string GetText(TrainingDto training, string setting) => setting switch
    {
        VaryingSettings.ActorBrain => GetBrainText(training, ActorSides.Hero),
        VaryingSettings.EnemyBrain => GetBrainText(training, ActorSides.Enemy),
        VaryingSettings.VisionRadius => SeriesTexts.GetVision(training.VisionRadius),
        VaryingSettings.EnemyVisionRadius => SeriesTexts.GetVision(training.Enemies.VisionRadius),
        VaryingSettings.EnemyValue when EnemyAmounts.Get(training.Enemies) is { } amount => EnemyAmounts.GetText(amount),
        _ => GetNumber(training, setting)?.ToString("0.####", Format.Culture) ?? Format.None,
    };

    private static string GetBrainText(TrainingDto training, string side) => GetBrain(training, side) is { } brain
        ? SeriesTexts.GetBrain(brain.Brain!, brain.ModelName, brain.IsModelDeleted)
        : Format.None;

    /// <summary>The settings with a meaning in this training, in the order of the form.</summary>
    public static IEnumerable<string> GetMeaningful(TrainingDto training)
    {
        var hasEnemies = training.Stages.Any(stage => stage.WithEnemies);
        return VaryingField.Settings.Where(setting => VaryingField.Of(setting) is var field
            && (hasEnemies || !field.IsOfEnemies)
            && (field.IsBrain ? GetBrain(training, field.Side!) is not null : GetNumber(training, setting) is not null));
    }
}

/// <summary>The brain of a side that did not learn.</summary>
/// <param name="ModelId">Of a trained model, also of a deleted one.</param>
/// <param name="ModelName">The current name, or the last one of a deleted model.</param>
/// <param name="VisionRadius">Of the side: with a model that of the model.</param>
internal sealed record SavedBrain(string? Brain, long? ModelId, string? ModelName, bool IsModelDeleted, int VisionRadius);
