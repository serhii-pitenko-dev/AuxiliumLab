namespace AiSandBox.Simulation.Contracts;

/// <summary>A side that learns in a training.</summary>
/// <param name="Learnings">How often it has learned until the last save. Null when it was not counted: before feature 0014.</param>
/// <param name="HasUsableModel">Its model can be chosen as a brain. Never when it has not learned.</param>
public sealed record LearningSideProgress(ActorSide Side, int? Learnings, bool HasUsableModel);
