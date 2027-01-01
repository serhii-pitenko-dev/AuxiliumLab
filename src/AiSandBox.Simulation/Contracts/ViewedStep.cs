using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// One applied step with everything that is needed to show it, also backwards, without the steps before it.
/// </summary>
/// <param name="Number">From 1, over the steps of all actors.</param>
/// <param name="Turn">From 1.</param>
/// <param name="ActorId">The actor that has made the step: the hero or an enemy.</param>
/// <param name="ActorPosition">The cell of this actor before the step.</param>
/// <param name="Changes">Empty when nothing has moved.</param>
/// <param name="Visible">
/// The cells that the hero sees after the step, whoever has made it, by Y and <see cref="CellRun.From"/>, in runs that are as long as possible.
/// Null: the whole map.
/// </param>
/// <param name="NewlySeen">
/// Those of the visible cells that the hero has not seen before in the episode, in runs like them, empty when there is none and
/// after every step of an enemy. Null: the whole map is visible.
/// </param>
/// <param name="EnemyView">What the enemies see after the step. Null when there are no enemies.</param>
/// <param name="Probabilities">See <see cref="EpisodeStep.Probabilities"/>. Null also in a recording without them.</param>
public sealed record ViewedStep(
    int Number,
    int Turn,
    ActorId ActorId,
    Position ActorPosition,
    ActorAction Action,
    StepResult Result,
    IReadOnlyList<ObjectShift> Changes,
    IReadOnlyList<CellRun>? Visible,
    IReadOnlyList<CellRun>? NewlySeen,
    EnemyView? EnemyView,
    MoveProbabilities? Probabilities);
