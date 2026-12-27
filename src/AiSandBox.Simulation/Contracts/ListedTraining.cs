namespace AiSandBox.Simulation.Contracts;

/// <summary>A training of the list, only with what names it.</summary>
public sealed record ListedTraining(long Id, string Name, TrainingState State);
