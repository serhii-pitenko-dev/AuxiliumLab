namespace AiSandBox.Simulation.Contracts;

/// <summary>The state after a step, for viewing.</summary>
/// <param name="Visible">The cells that the actor sees in this state, as in <see cref="ViewedStep.Visible"/>.</param>
/// <param name="Explored">
/// All cells that the actor has seen from the initial state up to this one, the visible ones included, in runs like them. Null:
/// the whole map is visible.
/// </param>
public sealed record ViewedState(WorldState State, IReadOnlyList<CellRun>? Visible, IReadOnlyList<CellRun>? Explored);
