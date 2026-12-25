namespace AiSandBox.Simulation.Contracts;

/// <param name="Width">10 to 150.</param>
/// <param name="Height">10 to 100.</param>
/// <param name="Episodes">100 to 1,000,000. The stage ends with the rollout that reaches this number.</param>
/// <param name="MaxTurns">1 to 10,000; turns x speed at most <see cref="TrainingLimits.MaxEpisodeSteps"/>.</param>
public sealed record TrainingStageSettings(int Width, int Height, int Episodes, int MaxTurns);
