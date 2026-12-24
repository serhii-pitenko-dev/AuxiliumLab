namespace AiSandBox.Simulation.Contracts;

/// <summary>The size of a rollout is <paramref name="Games"/> x <paramref name="StepsPerGame"/>.</summary>
public sealed record TrainerStage(int Games, int StepsPerGame);
