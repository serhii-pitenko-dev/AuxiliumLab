namespace AiSandBox.Simulation.Contracts;

/// <param name="Width">2 to 150.</param>
/// <param name="Height">1 to 100.</param>
/// <param name="Episodes">
/// 100 to 1,000,000. The stage ends with the rollout that reaches this number, in a training with enemies with the message.
/// </param>
/// <param name="MaxTurns">
/// 1 to 10,000; turns x speed of a side that learns at most <see cref="TrainingLimits.MaxEpisodeSteps"/>, and the steps of all
/// actors at most <see cref="EpisodeLimits.MaxEpisodeSteps"/>.
/// </param>
/// <param name="WithEnemies">
/// Its maps have the enemies of the training. A training with enemies can have stages without them only when the hero learns, and
/// at least one with them.
/// </param>
/// <param name="EnemyCount">
/// The number of enemies that the user has given this stage, 1 to 50, as many as have room. Null: it follows from the setting of
/// the training, and always null in a stage without enemies. Which one counts is decided only by
/// <see cref="TrainingSettings.GetEnemyCount(TrainingStageSettings)"/>.
/// </param>
public sealed record TrainingStageSettings(
    int Width, int Height, int Episodes, int MaxTurns, bool WithEnemies = false, int? EnemyCount = null);
