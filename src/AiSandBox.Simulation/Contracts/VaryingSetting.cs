namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// A setting that can have another value in every variant of an experiment, in the order in which they are offered. The names are
/// saved in the database, so none is ever changed. When each has a meaning, and more, is said by <see cref="VaryingSettings"/>.
/// </summary>
public enum VaryingSetting
{
    BlockSharePercent,

    /// <summary>Of the hero.</summary>
    ActorSpeed,

    /// <summary>Of the hero. It counts only for the variants in which the hero plays without a model.</summary>
    VisionRadius,

    /// <summary>Of the hero, with its model.</summary>
    ActorBrain,

    ThresholdPercent,
    LearningsPerPhase,
    ExitReward,
    CaughtPenalty,
    Penalty,
    WallPenalty,

    /// <summary>The value of the way that all variants have in common, above 0.</summary>
    EnemyValue,

    EnemyDistance,
    EnemySpeed,

    /// <summary>As <see cref="VisionRadius"/>.</summary>
    EnemyVisionRadius,

    /// <summary>With their model.</summary>
    EnemyBrain,

    EnemyCatchReward,
    EnemyCatchBonus,
    EnemyExitPenalty,
    EnemyPenalty,
    EnemyWallPenalty,
}
