using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The grid with its objects during one episode. Only the actors move.</summary>
internal sealed class World
{
    /// <summary>The place of the hero in the list of the actors.</summary>
    public const int Hero = 0;

    private readonly GridSize size;
    private readonly Exit exit;

    /// <summary>The hero first, then the enemies in the order of their ids.</summary>
    private readonly Actor[] actors;

    // Per cell, everything except the actors. Never changed after the constructor: all observations share them, and one can
    // be read for the first time much later.
    private readonly bool[] closed;
    private readonly bool[] opaque;
    private readonly VisibleCell[] cells;

    /// <summary>What the others see of every actor. Never changed either.</summary>
    private readonly VisibleObject[] visibleActors;

    /// <summary>The index of the cell of every actor.</summary>
    private readonly int[] actorCells;

    /// <summary>Per cell the enemy in it as its place in the list of the actors, 0 for none. Null without enemies.</summary>
    private readonly int[]? enemyInCell;

    /// <param name="state">A state that is known to be valid.</param>
    public World(WorldState state)
    {
        size = new GridSize(state.Width, state.Height);
        var objects = state.Objects.Select(GridObject.Create).ToArray();
        actors = [.. objects.OfType<Actor>().OrderBy(actor => actor.Side).ThenBy(actor => actor.Id)];
        visibleActors = [.. actors.Select(actor => actor.ToVisibleObject())];
        actorCells = [.. actors.Select(actor => size.IndexOf(actor.Position))];
        if (actors.Length > 1)
        {
            enemyInCell = new int[size.CellCount];
            for (var enemy = Hero + 1; enemy < actors.Length; enemy++)
            {
                enemyInCell[actorCells[enemy]] = enemy;
            }
        }

        exit = objects.OfType<Exit>().Single();
        closed = new bool[size.CellCount];
        opaque = FieldOfView.FindOpaqueCells(size, objects.Where(item => item is not Actor));
        cells = new VisibleCell[size.CellCount];
        for (var index = 0; index < cells.Length; index++)
        {
            cells[index] = new VisibleCell(size.PositionAt(index), []);
        }

        foreach (var item in objects.Where(item => item is not Actor))
        {
            var index = size.IndexOf(item.Position);
            closed[index] |= !item.Passable;
            cells[index] = cells[index] with { Objects = [.. cells[index].Objects, item.ToVisibleObject()] };
        }

        // The path has both of its ends.
        ShortestPath = PathSearch.FindPath(size, closed, actors[Hero].Position, exit.Position, Movement.All)!.Count - 1;
    }

    public int ActorCount => actors.Length;

    /// <summary>The smallest number of steps from the first cell of the hero to the exit. Enemies do not count.</summary>
    public int ShortestPath { get; }

    public bool HeroIsOnExit => actors[Hero].Position == exit.Position;

    /// <summary>
    /// The enemy in the cell of the hero, whoever of the two entered it, as its place in the list of the actors. This is also
    /// its number, because the hero has the place 0. Null when there is none.
    /// </summary>
    public int? CaughtBy => enemyInCell?[actorCells[Hero]] is { } enemy and not 0 ? enemy : null;

    /// <param name="actor">The place in the list: <see cref="Hero"/>, then the enemies.</param>
    public ActorId GetId(int actor) => new(actors[actor].Id);

    /// <summary>Moves an actor one cell. Changes nothing when it cannot enter the target cell.</summary>
    /// <param name="actor">See <see cref="GetId"/>.</param>
    public MoveResult TryMove(int actor, ActorAction move, out ObjectMove change)
    {
        var moved = actors[actor];
        var target = Movement.Target(moved.Position, move);
        var result = CheckEntry(moved, target);
        if (result != MoveResult.Moved)
        {
            change = default;
            return result;
        }

        var cell = size.IndexOf(target);
        if (moved.Side == ActorSide.Enemy)
        {
            enemyInCell![actorCells[actor]] = 0;
            enemyInCell[cell] = actor;
        }

        actorCells[actor] = cell;
        moved.MoveTo(target);
        change = new ObjectMove(moved.Id, target);
        return result;
    }

    /// <summary>
    /// Whether the hero sees an enemy in the cell that it would enter. Asked before the move: afterwards both are in one cell. The
    /// sight costs nothing unless there is an enemy.
    /// </summary>
    /// <param name="visionRadius">Of the hero, see <see cref="EpisodeSetup.VisionRadius"/>.</param>
    public bool HeroWouldEnterVisibleEnemy(ActorAction move, int visionRadius)
    {
        var target = Movement.Target(actors[Hero].Position, move);
        return enemyInCell is not null
            && size.Contains(target)
            && enemyInCell[size.IndexOf(target)] != 0
            && See(Hero, visionRadius).Contains(size.IndexOf(target));
    }

    /// <summary>What an actor sees from its cell now. It stays as it is when the actors move on.</summary>
    /// <param name="actor">See <see cref="GetId"/>.</param>
    /// <param name="visionRadius">See <see cref="EpisodeSetup.VisionRadius"/>.</param>
    public Observation Observe(int actor, int visionRadius, int stepsLeftInTurn, StepResult? previousResult) =>
        new(
            GetId(actor),
            actors[actor].Position,
            stepsLeftInTurn,
            previousResult,
            size.Width,
            size.Height,
            See(actor, visionRadius));

    private VisibleCells See(int actor, int visionRadius) =>
        new(size, cells, opaque, visibleActors, [.. actorCells], actor, visionRadius);

    /// <summary>
    /// The one rule who can enter which cell. Blocks and the edge stop everybody; the exit and other enemies stop only an
    /// enemy. The hero and an enemy can enter the cell of each other, which ends the episode.
    /// </summary>
    /// <returns><see cref="MoveResult.Moved"/> when it can.</returns>
    private MoveResult CheckEntry(Actor actor, Position target)
    {
        if (!size.Contains(target) || closed[size.IndexOf(target)])
        {
            return MoveResult.BlockedByWall;
        }

        if (actor.Side == ActorSide.Hero)
        {
            return MoveResult.Moved;
        }

        return target == exit.Position ? MoveResult.BlockedByExit
            : enemyInCell![size.IndexOf(target)] != 0 ? MoveResult.BlockedByEnemy
            : MoveResult.Moved;
    }
}
