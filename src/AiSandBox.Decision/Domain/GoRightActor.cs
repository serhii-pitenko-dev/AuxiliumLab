using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// One actor with the GoRight brain in one episode: what it remembers and how it decides (spec 0012, requirements 2 to 5).
/// </summary>
/// <param name="goesUp">The side at the start: up or down.</param>
internal sealed class GoRightActor(bool goesUp)
{
    // The order is a rule of this brain: the first of several equally good moves is taken.
    private static readonly (ActorAction Action, int X, int Y)[] Moves =
    [
        (ActorAction.Right, 1, 0), (ActorAction.Left, -1, 0), (ActorAction.Up, 0, 1), (ActorAction.Down, 0, -1),
        (ActorAction.UpRight, 1, 1), (ActorAction.DownRight, 1, -1), (ActorAction.UpLeft, -1, 1), (ActorAction.DownLeft, -1, -1),
    ];

    private bool goesUp = goesUp;

    /// <summary>Null before the first observation, which has the size of the grid.</summary>
    private CellMemory? memory;

    /// <summary>The open cell that the actor goes to.</summary>
    private Position? target;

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

        var action = Choose(memory, observation.Position);
        entered = action == ActorAction.Stay ? null : Move(observation.Position, action);
        return action;
    }

    /// <summary>The first rule that applies.</summary>
    private ActorAction Choose(CellMemory memory, Position actor)
    {
        var distances = memory.FindDistancesFromActor(actor);
        if (memory.Exit is { } exit && distances[exit] is not null)
        {
            return GoTo(memory, actor, exit);
        }

        var openCells = memory.FindRightmostOpenCells(distances);
        if (openCells.Count == 0)
        {
            // Only when the observations contradict each other.
            target = null;
            return ActorAction.Stay;
        }

        // The target is kept while it is one of these cells, also when another one is nearer now. Without this the actor
        // could go to and fro for ever.
        if (target is not { } goal || !openCells.Contains(goal))
        {
            goal = ChooseTarget(memory, actor, openCells, distances);
            target = goal;
        }

        return goal == actor ? Try(memory, actor) : GoTo(memory, actor, goal);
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
    private ActorAction Try(CellMemory memory, Position actor) => Moves
        .Where(move => memory.IsUnknown(new Position(actor.X + move.X, actor.Y + move.Y)))
        .MaxBy(move => (move.X, goesUp ? move.Y : -move.Y))
        .Action;

    /// <summary>The first move of a shortest path over remembered free cells to a reachable cell.</summary>
    private static ActorAction GoTo(CellMemory memory, Position actor, Position goal)
    {
        var distances = memory.FindDistancesFromGoal(goal);
        foreach (var (action, x, y) in Moves)
        {
            var next = new Position(actor.X + x, actor.Y + y);
            if (memory.Contains(next) && distances[next] < distances[actor])
            {
                return action;
            }
        }

        // The actor is on the exit already. In a real episode there is no such decision.
        return ActorAction.Stay;
    }

    private static Position Move(Position position, ActorAction action)
    {
        var move = Array.Find(Moves, move => move.Action == action);
        return new Position(position.X + move.X, position.Y + move.Y);
    }
}
