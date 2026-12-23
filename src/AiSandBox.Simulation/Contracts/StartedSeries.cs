namespace AiSandBox.Simulation.Contracts;

/// <summary>The series that a start has given.</summary>
/// <param name="Created">
/// False: an earlier start with the same <see cref="StartSeriesCommand.RequestKey"/> has created it, and nothing was changed.
/// </param>
public sealed record StartedSeries(long Id, long Seed, bool Created);
