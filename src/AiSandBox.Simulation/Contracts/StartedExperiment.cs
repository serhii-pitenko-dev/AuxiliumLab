namespace AiSandBox.Simulation.Contracts;

/// <summary>The experiment that a start has given.</summary>
/// <param name="Seed">Of all its trainings.</param>
/// <param name="Created">
/// False: an earlier start with the same <see cref="StartExperimentCommand.RequestKey"/> has created it, and nothing was changed.
/// </param>
public sealed record StartedExperiment(long Id, string Name, long Seed, bool Created);
