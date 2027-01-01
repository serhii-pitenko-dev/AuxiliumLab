namespace AiSandBox.Simulation.Contracts;

/// <summary>The state after a step, for viewing.</summary>
/// <param name="Visible">The cells that the hero sees in this state, as in <see cref="ViewedStep.Visible"/>.</param>
/// <param name="Explored">
/// All cells that the hero has seen from the initial state up to this one, the visible ones included, in runs like them. Null:
/// the whole map is visible.
/// </param>
/// <param name="EnemyView">What the enemies see in this state. Null when there are no enemies.</param>
/// <param name="Actors">The same in every state: the hero first, then the enemies in the order of their ids.</param>
public sealed record ViewedState(
    WorldState State,
    IReadOnlyList<CellRun>? Visible,
    IReadOnlyList<CellRun>? Explored,
    EnemyView? EnemyView,
    IReadOnlyList<EpisodeActor> Actors);
