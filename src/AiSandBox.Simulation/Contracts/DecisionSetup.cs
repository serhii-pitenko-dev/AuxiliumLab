namespace AiSandBox.Simulation.Contracts;

/// <summary>What the decision session knows before the first observation; never the map.</summary>
public sealed record DecisionSetup(long Seed, IReadOnlyList<ActorSetup> Actors);
