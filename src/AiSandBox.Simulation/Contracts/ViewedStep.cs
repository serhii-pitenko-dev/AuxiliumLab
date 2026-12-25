using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// One applied step with everything that is needed to show it, also backwards, without the steps before it.
/// </summary>
/// <param name="Number">From 1.</param>
/// <param name="Turn">From 1.</param>
/// <param name="ActorPosition">The cell of the actor before the step.</param>
/// <param name="Changes">Empty when nothing has moved.</param>
/// <param name="Visible">
/// The cells that the actor sees after the step, by Y and <see cref="CellRun.From"/>, in runs that are as long as possible.
/// Null: the whole map.
/// </param>
/// <param name="NewlySeen">
/// Those of the visible cells that the actor has not seen before in the episode, in runs like them, empty when there is none.
/// Null: the whole map is visible.
/// </param>
public sealed record ViewedStep(
    int Number,
    int Turn,
    ActorId ActorId,
    Position ActorPosition,
    ActorAction Action,
    StepResult Result,
    IReadOnlyList<ObjectShift> Changes,
    IReadOnlyList<CellRun>? Visible,
    IReadOnlyList<CellRun>? NewlySeen);
