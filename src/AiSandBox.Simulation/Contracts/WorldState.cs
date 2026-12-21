namespace AiSandBox.Simulation.Contracts;

/// <summary>The state of the world: the grid size and all objects, in no promised order.</summary>
public sealed record WorldState(int Width, int Height, IReadOnlyList<GridObjectState> Objects);
