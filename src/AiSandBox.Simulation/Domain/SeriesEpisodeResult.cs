using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The saved result of one episode of a series. Its seed follows from the series and the number.</summary>
internal sealed class SeriesEpisodeResult(
    long seriesId,
    int number,
    EpisodeOutcome outcome,
    int turns,
    int steps,
    int blockedSteps)
{
    public long SeriesId { get; } = seriesId;

    /// <summary>The episode number, from 1.</summary>
    public int Number { get; } = number;

    public EpisodeOutcome Outcome { get; } = outcome;

    public int Turns { get; } = turns;

    public int Steps { get; } = steps;

    public int BlockedSteps { get; } = blockedSteps;
}
