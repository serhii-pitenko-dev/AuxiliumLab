namespace AiSandBox.Simulation.Contracts;

/// <summary>The training that a start has given.</summary>
/// <param name="Name">The current one.</param>
/// <param name="Created">
/// False: an earlier start with the same <see cref="StartTrainingCommand.RequestKey"/> has created it, and nothing was changed.
/// </param>
public sealed record StartedTraining(long Id, string Name, long Seed, bool Created);
