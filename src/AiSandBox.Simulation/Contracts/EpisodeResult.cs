namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// <see cref="Turns"/> includes the turn in which the episode ended, also when it was not used up.
/// <see cref="ShortestPath"/> is the smallest number of steps from the actor to the exit on the initial map, at least 1.
/// </summary>
public sealed record EpisodeResult(
    EpisodeOutcome Outcome,
    int Turns,
    int Steps,
    int BlockedSteps,
    long Seed,
    int ShortestPath);
