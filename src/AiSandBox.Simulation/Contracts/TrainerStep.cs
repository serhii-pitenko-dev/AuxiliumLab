namespace AiSandBox.Simulation.Contracts;

/// <summary>What has happened since the last actions. Both lists can be empty.</summary>
/// <param name="Completed">Every decision comes here exactly once.</param>
/// <param name="Deciders">The actors that need an action now, each at most once.</param>
public readonly record struct TrainerStep(
    IReadOnlyList<CompletedDecision> Completed, IReadOnlyList<DecidingActor> Deciders);
