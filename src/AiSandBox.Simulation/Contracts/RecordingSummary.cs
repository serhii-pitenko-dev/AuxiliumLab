namespace AiSandBox.Simulation.Contracts;

/// <summary>The result of a recorded episode and the time when both were saved.</summary>
public sealed record RecordingSummary(
    int Episode,
    EpisodeOutcome Outcome,
    int Turns,
    int Steps,
    int BlockedSteps,
    int? ShortestPath,
    long Seed,
    DateTimeOffset Saved);
