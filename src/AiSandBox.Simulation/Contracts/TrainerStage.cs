namespace AiSandBox.Simulation.Contracts;

/// <param name="Games">They are numbered from 0.</param>
/// <param name="RolloutDecisions">A side learns as soon as it has at least so many completed decisions. At least 2.</param>
/// <param name="MinLastDecisions">
/// At the end of the stage a side learns once more from at least so many completed decisions; fewer are dropped. From 2 to
/// <paramref name="RolloutDecisions"/>.
/// </param>
public sealed record TrainerStage(int Games, int RolloutDecisions, int MinLastDecisions);
