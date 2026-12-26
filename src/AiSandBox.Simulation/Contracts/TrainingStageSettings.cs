namespace AiSandBox.Simulation.Contracts;

/// <param name="Width">10 to 150.</param>
/// <param name="Height">10 to 100.</param>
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
public sealed record TrainingStageSettings(int Width, int Height, int Episodes, int MaxTurns, bool WithEnemies = false);
