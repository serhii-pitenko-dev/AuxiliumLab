using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// One actor with the GoRight brain in one episode: what it remembers and how it decides (spec 0012, requirements 2 to 5, and
/// with visible enemies spec 0014, requirement 11).
/// </summary>
/// <param name="goesUp">The side at the start: up or down.</param>
internal sealed class GoRightActor(bool goesUp)
{
    /// <summary>So far from a visible enemy the cells are closed, counted as max(|dx|, |dy|).</summary>
    private const int ClosedDistance = 2;

    private bool goesUp = goesUp;

    /// <summary>Null before the first observation, which has the size of the grid.</summary>
    private CellMemory? memory;

    /// <summary>The open cell that the actor goes to.</summary>
    private Position? target;

    // Null until the first enemy is seen. Made anew from every observation with enemies, never a part of the memory.

    /// <summary>The cells of the visible enemies.</summary>
    private CellSet? enemyCells;

    /// <summary>The closed zone: all cells near a visible enemy.</summary>
    private CellSet? zone;

    /// <summary>The cell that the previous action wanted to enter. Null before the first one and after <i>stay</i>.</summary>
    private Position? entered;

    public ActorAction Decide(Observation observation)
    {
        memory ??= new CellMemory(observation.GridWidth, observation.GridHeight);
        if (observation.PreviousResult == StepResult.Blocked && entered is { } blocked && memory.Contains(blocked))
        {
            memory.AddBlock(blocked);
        }

        memory.Add(observation);

        var action = memory.VisibleActors.Count == 0
            ? Choose(memory, observation.Position)
            : ChooseWithEnemies(memory, observation.Position, observation.StepsLeftInTurn);
        entered = Moves.GetTarget(observation.Position, action);
        return action;
    }

    private ActorAction Choose(CellMemory memory, Position actor)
    {
        if (Search(memory, actor, closed: null) is { } action)
        {
            return action;
        }

        // Only when the observations contradict each other.
        target = null;
        return ActorAction.Stay;
    }

    /// <summary>The first rule that applies while the hero sees enemies.</summary>
    private ActorAction ChooseWithEnemies(CellMemory memory, Position actor, int stepsLeft)
    {
        Position[] enemies = [.. memory.VisibleActors.Select(enemy => enemy.Position)];
        enemyCells ??= new CellSet(memory.Width, memory.Height);
        zone ??= new CellSet(memory.Width, memory.Height);
        enemyCells.Clear();
        zone.Clear();
        foreach (var enemy in enemies)
        {
            enemyCells.Add(enemy);
            zone.Add(enemy, ClosedDistance);
        }

        // No enemy moves before the hero is there.
        if (memory.Exit is { } exit
            && memory.FindDistancesFromGoal(exit, enemyCells, until: actor) is var fromExit
            && fromExit[actor] <= stepsLeft
            && Moves.FindFirstOfPath(memory, fromExit, actor) is { } action)
        {
            return action;
        }

        return (zone.Contains(actor) ? null : Search(memory, actor, zone)) ?? Retreat(memory, actor, enemies, enemyCells);
    }

    /// <summary>
    /// Goes away from the enemies: to the cell whose nearest enemy is farthest, its own one included. The target and the side
    /// stay as they are for the time after it.
    /// </summary>
    private static ActorAction Retreat(CellMemory memory, Position actor, Position[] enemies, CellSet enemyCells)
    {
        var distances = memory.FindDistancesFromNearest(enemies);
        var best = ActorAction.Stay;
        var farthest = GetDistance(actor);
        foreach (var (action, x, y) in Moves.All)
        {
            var next = new Position(actor.X + x, actor.Y + y);
            if (memory.Contains(next) && memory.IsFree(next) && !enemyCells.Contains(next) && GetDistance(next) > farthest)
            {
                (best, farthest) = (action, GetDistance(next));
            }
        }

        return best;

        // No enemy can come there: farther than everything else.
        int GetDistance(Position cell) => distances[cell] ?? int.MaxValue;
    }

    /// <summary>The rules of spec 0012. Null when there is neither a way to the exit nor an open cell.</summary>
    /// <param name="closed">Cells that are closed for ways and targets. Null: none.</param>
    private ActorAction? Search(CellMemory memory, Position actor, CellSet? closed)
    {
        var distances = memory.FindDistancesFromActor(actor, closed);
        if (memory.Exit is { } exit && distances[exit] is not null)
        {
            return GoTo(memory, actor, exit, closed);
        }

        var openCells = memory.FindRightmostOpenCells(distances, closed);
        if (openCells.Count == 0)
        {
            return null;
        }

        // The target is kept while it is one of these cells, also when another one is nearer now. Without this the actor
        // could go to and fro for ever.
        if (target is not { } goal || !openCells.Contains(goal))
        {
            goal = ChooseTarget(memory, actor, openCells, distances);
            target = goal;
        }

        return goal == actor ? Try(memory, actor, closed) : GoTo(memory, actor, goal, closed);
    }

    /// <param name="openCells">All with the same X.</param>
    private Position ChooseTarget(CellMemory memory, Position actor, List<Position> openCells, Distances distances)
    {
        var candidates = openCells;
        var lastColumn = memory.Width - 1;
        if (actor.X == lastColumn && openCells[0].X == lastColumn)
        {
            var onSide = openCells.FindAll(cell => goesUp ? cell.Y >= actor.Y : cell.Y <= actor.Y);
            if (onSide.Count > 0)
            {
                candidates = onSide;
            }
            else
            {
                goesUp = !goesUp;
            }
        }

        return candidates.MinBy(cell => (distances[cell], goesUp ? -cell.Y : cell.Y));
    }

    /// <summary>Moves into an unknown neighbour. An open cell always has one.</summary>
    private ActorAction Try(CellMemory memory, Position actor, CellSet? closed) => Moves.All
        .Where(move => new Position(actor.X + move.X, actor.Y + move.Y) is var cell
            && memory.IsUnknown(cell)
            && closed?.Contains(cell) is not true)
        .MaxBy(move => (move.X, goesUp ? move.Y : -move.Y))
        .Action;

    /// <summary>The first move of a shortest path over remembered free cells to a reachable cell.</summary>
    private static ActorAction GoTo(CellMemory memory, Position actor, Position goal, CellSet? closed) =>
        // Without a move the actor is on the exit already. In a real episode there is no such decision.
        Moves.FindFirstOfPath(memory, memory.FindDistancesFromGoal(goal, closed), actor) ?? ActorAction.Stay;
}
