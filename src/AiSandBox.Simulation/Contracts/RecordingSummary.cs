namespace AiSandBox.Simulation.Contracts;

/// <summary>The result of a recorded episode and the time when both were saved.</summary>
/// <param name="Steps">Of the hero, like the blocked ones.</param>
/// <param name="AllSteps">Of all actors: the number of the last step of the recording.</param>
/// <param name="CaughtBy">The number of the enemy that has caught the hero, from 1. Only with <see cref="EpisodeOutcome.Caught"/>.</param>
public sealed record RecordingSummary(
    int Episode,
    EpisodeOutcome Outcome,
    int? CaughtBy,
    int Turns,
    int Steps,
    int AllSteps,
    int BlockedSteps,
    int? ShortestPath,
    long Seed,
    DateTimeOffset Saved);
