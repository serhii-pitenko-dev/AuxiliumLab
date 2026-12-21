using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// What an actor knows before a step. It never changes, so a brain can keep it. <see cref="VisibleCells"/> lists every
/// visible cell, also an empty one, in no promised order; a cell that is not listed is not visible.
/// <see cref="PreviousResult"/> is null before the actor's first step.
/// </summary>
public sealed record Observation(
    ActorId ActorId,
    Position Position,
    int StepsLeftInTurn,
    StepResult? PreviousResult,
    int GridWidth,
    int GridHeight,
    IReadOnlyList<VisibleCell> VisibleCells);
