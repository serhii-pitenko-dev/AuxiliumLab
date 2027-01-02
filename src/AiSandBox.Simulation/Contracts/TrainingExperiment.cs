namespace AiSandBox.Simulation.Contracts;

/// <summary>The experiment that a training belongs to.</summary>
/// <param name="Id">Of the experiment.</param>
/// <param name="Name">Of the experiment.</param>
/// <param name="Variant">The saved number of the training in it, from 1. It never changes.</param>
public sealed record TrainingExperiment(long Id, string Name, int Variant);
