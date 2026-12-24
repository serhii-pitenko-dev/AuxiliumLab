namespace AiSandBox.Simulation.Contracts;

/// <summary>The state after a step, for viewing.</summary>
/// <param name="Visible">The cells that the actor sees in this state, as in <see cref="ViewedStep.Visible"/>.</param>
public sealed record ViewedState(WorldState State, IReadOnlyList<CellRun>? Visible);
