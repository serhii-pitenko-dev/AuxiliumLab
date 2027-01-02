namespace AiSandBox.Simulation.Contracts;

/// <summary>What the values of <see cref="VaryingSetting"/> mean.</summary>
public static class VaryingSettings
{
    /// <summary>
    /// Those that can vary in an experiment of such trainings. What has a meaning there is said only by
    /// <see cref="TrainingSettings.GetDefaults"/>.
    /// </summary>
    public static IReadOnlyList<VaryingSetting> GetAll(LearningMode learns, bool hasEnemies)
    {
        var defaults = TrainingSettings.GetDefaults(learns, hasEnemies);
        return [.. Enum.GetValues<VaryingSetting>().Where(setting => HasMeaning(setting, defaults))];
    }

    /// <summary>
    /// It changes the game itself, so that results with different values of it cannot be compared directly. The others change only
    /// what is learned from a game.
    /// </summary>
    public static bool ChangesGame(this VaryingSetting setting) => setting switch
    {
        VaryingSetting.BlockSharePercent or VaryingSetting.ActorSpeed or VaryingSetting.VisionRadius
            or VaryingSetting.ActorBrain or VaryingSetting.EnemyValue or VaryingSetting.EnemyDistance
            or VaryingSetting.EnemySpeed or VaryingSetting.EnemyVisionRadius or VaryingSetting.EnemyBrain => true,
        VaryingSetting.ThresholdPercent or VaryingSetting.LearningsPerPhase or VaryingSetting.ExitReward
            or VaryingSetting.CaughtPenalty or VaryingSetting.Penalty or VaryingSetting.WallPenalty
            or VaryingSetting.EnemyCatchReward or VaryingSetting.EnemyCatchBonus or VaryingSetting.EnemyExitPenalty
            or VaryingSetting.EnemyPenalty or VaryingSetting.EnemyWallPenalty => false,
        _ => throw Unknown(setting),
    };

    private static bool HasMeaning(VaryingSetting setting, TrainingSettings defaults) => setting switch
    {
        VaryingSetting.BlockSharePercent or VaryingSetting.ActorSpeed or VaryingSetting.VisionRadius => true,
        VaryingSetting.ActorBrain => defaults.ActorBrain is not null,
        VaryingSetting.ThresholdPercent => defaults.ThresholdPercent is not null,
        VaryingSetting.LearningsPerPhase => defaults.LearningsPerPhase is not null,
        VaryingSetting.ExitReward => defaults.ExitReward is not null,
        VaryingSetting.CaughtPenalty => defaults.CaughtPenalty is not null,
        VaryingSetting.Penalty => defaults.Penalty is not null,
        VaryingSetting.WallPenalty => defaults.WallPenalty is not null,
        VaryingSetting.EnemyValue or VaryingSetting.EnemyDistance or VaryingSetting.EnemySpeed
            or VaryingSetting.EnemyVisionRadius => defaults.HasEnemies,
        VaryingSetting.EnemyBrain => defaults.Enemies.Brain is not null,
        VaryingSetting.EnemyCatchReward or VaryingSetting.EnemyCatchBonus or VaryingSetting.EnemyExitPenalty
            or VaryingSetting.EnemyPenalty or VaryingSetting.EnemyWallPenalty => defaults.EnemyRewards is not null,
        _ => throw Unknown(setting),
    };

    private static ArgumentOutOfRangeException Unknown(VaryingSetting setting) =>
        new(nameof(setting), setting, "Unknown setting.");
}
