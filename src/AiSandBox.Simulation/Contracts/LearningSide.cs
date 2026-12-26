namespace AiSandBox.Simulation.Contracts;

/// <summary>A side with a model of its own in the trainer.</summary>
/// <param name="InputSize">How many numbers one input has, in all stages.</param>
public sealed record LearningSide(ActorSide Side, int InputSize);
