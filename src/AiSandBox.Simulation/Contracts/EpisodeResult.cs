namespace AiSandBox.Simulation.Contracts;

/// <summary><see cref="Turns"/> includes the turn in which the episode ended, also when it was not used up.</summary>
public sealed record EpisodeResult(EpisodeOutcome Outcome, int Turns, int Steps, int BlockedSteps, long Seed);
