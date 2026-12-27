namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// <see cref="Turns"/> includes the turn in which the episode ended, also when it was not used up. <see cref="Steps"/> and
/// <see cref="BlockedSteps"/> are those of the hero.
/// <see cref="ShortestPath"/> is the smallest number of steps from the hero to the exit on the initial map, at least 1. It
/// ignores enemies.
/// </summary>
public sealed record EpisodeResult(
    EpisodeOutcome Outcome,
    int Turns,
    int Steps,
    int BlockedSteps,
    long Seed,
    int ShortestPath)
{
    /// <summary>The steps of all actors: the number of the last one. Without enemies equal to <see cref="Steps"/>.</summary>
    public int AllSteps { get; init; } = Steps;

    /// <summary>
    /// The enemy in the cell of the hero, whoever of the two entered it. Null with every other outcome than
    /// <see cref="EpisodeOutcome.Caught"/>.
    /// </summary>
    public ActorId? CaughtBy { get; init; }

    /// <summary>The number of this enemy: its place among the enemies in the order of their ids, from 1.</summary>
    public int? CaughtByNumber { get; init; }

    /// <summary>
    /// The hero has ended the episode by entering the cell of an enemy that it saw before this step, whatever its brain does with
    /// what it sees. False when an enemy has entered the cell of the hero, or the hero did not see it.
    /// </summary>
    public bool WalkedIntoEnemy { get; init; }

    /// <summary>The steps of enemies that another enemy has blocked.</summary>
    public int EnemyStepsBlockedByEnemy { get; init; }
}
