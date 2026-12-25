using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The saved result of one episode of a series. Its seed follows from the series and the number.</summary>
internal sealed class SeriesEpisodeResult(
    long seriesId,
    int number,
    EpisodeOutcome outcome,
    int? caughtBy,
    int turns,
    int steps,
    int allSteps,
    int blockedSteps,
    int? shortestPath)
{
    public long SeriesId { get; } = seriesId;

    /// <summary>The episode number, from 1.</summary>
    public int Number { get; } = number;

    public EpisodeOutcome Outcome { get; } = outcome;

    /// <summary>The number of the enemy that has caught the hero, from 1. Null with every other outcome.</summary>
    public int? CaughtBy { get; } = caughtBy;

    public int Turns { get; } = turns;

    /// <summary>Of the hero, like the blocked ones.</summary>
    public int Steps { get; } = steps;

    /// <summary>Of all actors.</summary>
    public int AllSteps { get; } = allSteps;

    public int BlockedSteps { get; } = blockedSteps;

    /// <summary>Null when the result was saved before feature 0008, which added the shortest path.</summary>
    public int? ShortestPath { get; } = shortestPath;
}
