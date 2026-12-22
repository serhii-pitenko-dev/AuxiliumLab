namespace AiSandBox.Simulation.Contracts;

/// <param name="Settings">The same for all episodes.</param>
/// <param name="Seed">The seeds of all episodes are derived from it.</param>
/// <param name="Threads">
/// Episodes at the same time, 1 to <see cref="ProcessorCount"/>. Null: the configured number at the moment when the series
/// starts to run.
/// </param>
public sealed record StartSeriesCommand(SeriesSettings Settings, long Seed, int? Threads);
