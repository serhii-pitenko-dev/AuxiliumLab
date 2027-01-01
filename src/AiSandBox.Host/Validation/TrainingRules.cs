using AiSandBox.Host.Trainings;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>What a start and a proposal have in common.</summary>
internal static class TrainingRules
{
    /// <summary>Accepts null: an omitted mode gets its default. Only names, no numbers.</summary>
    public static void MustBeAMode<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(name => TryGetMode(name, out _))
        .WithMessage($"Must be one of: {string.Join(", ", LearningModes.All)}.");

    /// <returns>False when the name is not that of a mode.</returns>
    public static bool TryGetMode(string? name, out LearningMode mode)
    {
        mode = default;
        if (name is not null
            && !LearningModes.All.Any(item => string.Equals(item.ToString(), name, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        mode = TrainingMapping.ToMode(name);
        return true;
    }

    /// <summary>What is wrong with the setting of the enemies in this mode. Null: nothing.</summary>
    public static string? GetErrorOfAmount(LearningMode mode, EnemyAmount amount) =>
        amount.Value > 0 || !mode.NeedsEnemies() ? null
        : amount.Way == EnemyWay.FixedNumber ? $"Must be at least 1 when {mode} learns."
        : $"Must be above 0 when {mode} learns.";

    /// <summary>Both are given and within the limits of a stage.</summary>
    public static bool IsSize(int? width, int? height) =>
        width is >= TrainingLimits.MinWidth and <= TrainingLimits.MaxWidth
        && height is >= TrainingLimits.MinHeight and <= TrainingLimits.MaxHeight;

    /// <summary>Both are within their limits, so the most enemies of a map can be calculated.</summary>
    public static bool IsRoomKnown(int distance, int blockSharePercent) =>
        distance is >= EpisodeLimits.MinEnemyDistance and <= EpisodeLimits.MaxEnemyDistance
        && blockSharePercent is >= EpisodeLimits.MinBlockSharePercent and <= EpisodeLimits.MaxBlockSharePercent;

    /// <summary>What is wrong with the distance for a map of this width. Null: nothing.</summary>
    public static string? GetErrorOfDistance(int distance, int width) =>
        distance >= width ? $"Must be smaller than the width of every map with enemies, but one has {width}." : null;

    /// <summary>Accepts null: an omitted reward gets its default.</summary>
    public static void MustBeAReward<T>(this IRuleBuilder<T, decimal?> rule, decimal min, decimal max) =>
        rule.MustBeAReward(min, max, TrainingLimits.MaxRewardDecimals);

    /// <summary>The same for the price of one hit into a wall, which has limits of its own.</summary>
    public static void MustBeAWallPenalty<T>(this IRuleBuilder<T, decimal?> rule) => rule.MustBeAReward(
        TrainingLimits.MinWallPenalty, TrainingLimits.MaxPenalty, TrainingLimits.MaxWallPenaltyDecimals);

    private static void MustBeAReward<T>(this IRuleBuilder<T, decimal?> rule, decimal min, decimal max, int decimals) => rule
        .InclusiveBetween(min, max)
        .Must(reward => DecimalRules.HasAtMost(reward, decimals))
        .WithMessage(DecimalRules.GetMessage(decimals));
}
