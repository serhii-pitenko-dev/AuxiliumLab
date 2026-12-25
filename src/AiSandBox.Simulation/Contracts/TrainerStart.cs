namespace AiSandBox.Simulation.Contracts;

/// <param name="Seed">For the random numbers of the trainer.</param>
/// <param name="InputVersion">See <see cref="IModelInputs.Version"/>.</param>
/// <param name="InputSize">How many numbers one input has, in all stages.</param>
public sealed record TrainerStart(long Seed, int InputVersion, int InputSize);
