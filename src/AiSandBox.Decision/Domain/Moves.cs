using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>The moves in the order of spec 0012, requirement 4: of several equally good ones a brain takes the first.</summary>
internal static class Moves
{
    public static readonly (ActorAction Action, int X, int Y)[] All =
    [
        (ActorAction.Right, 1, 0), (ActorAction.Left, -1, 0), (ActorAction.Up, 0, 1), (ActorAction.Down, 0, -1),
        (ActorAction.UpRight, 1, 1), (ActorAction.DownRight, 1, -1), (ActorAction.UpLeft, -1, 1), (ActorAction.DownLeft, -1, -1),
    ];

    /// <summary>The cell that an action wants to enter. Null for <i>stay</i>.</summary>
    public static Position? GetTarget(Position position, ActorAction action)
    {
        if (action == ActorAction.Stay)
        {
            return null;
        }

        var move = Array.Find(All, move => move.Action == action);
        return new Position(position.X + move.X, position.Y + move.Y);
    }

    /// <summary>The first move of a shortest path. Null when the actor is at the goal already, or there is no path.</summary>
    /// <param name="fromGoal">The distances from the goal, at least up to the cell of the actor.</param>
    public static ActorAction? FindFirstOfPath(CellMemory memory, Distances fromGoal, Position actor)
    {
        foreach (var (action, x, y) in All)
        {
            var next = new Position(actor.X + x, actor.Y + y);
            if (memory.Contains(next) && fromGoal[next] < fromGoal[actor])
            {
                return action;
            }
        }

        return null;
    }
}
