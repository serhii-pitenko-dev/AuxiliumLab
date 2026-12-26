namespace AiSandBox.Simulation.Contracts;

/// <summary>One learning of one side, as the trainer has reported it.</summary>
/// <param name="Decisions">How many completed decisions it has learned from. At least 1.</param>
/// <param name="Randomness">
/// 1: all actions are equally likely; 0: always one certain action. Null when it was not a finite number.
/// </param>
/// <param name="Prediction">
/// The share of the variance of the returns that the model explains. 1: all of it; 0: none; below 0: worse than none. Null when
/// it was not a finite number, for example because all returns were equal.
/// </param>
public sealed record LearningFigures(int Decisions, double? Randomness, double? Prediction);
