using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Contracts;

/// <summary>How many episodes were lost with this outcome.</summary>
public sealed record LossCount(EpisodeOutcome Outcome, int Episodes);
