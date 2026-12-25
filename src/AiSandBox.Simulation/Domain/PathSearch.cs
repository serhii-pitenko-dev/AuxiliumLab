using System.Collections.Immutable;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

internal static class PathSearch
{
    /// <summary>
    /// Finds a shortest path with these moves. Returns the indexes of its cells with both ends, or null when there is no
    /// path. <paramref name="closed"/> tells for each cell whether it cannot be entered.
    /// </summary>
    public static HashSet<int>? FindPath(
        GridSize size, bool[] closed, Position start, Position goal, ImmutableArray<ActorAction> moves)
    {
        var startCell = size.IndexOf(start);
        var goalCell = size.IndexOf(goal);
        var previous = new int[size.CellCount];
        Array.Fill(previous, -1);
        previous[startCell] = startCell;
        var queue = new Queue<int>([startCell]);
        while (queue.TryDequeue(out var cell))
        {
            if (cell == goalCell)
            {
                return CollectPath(previous, startCell, goalCell);
            }

            foreach (var move in moves)
            {
                var target = Movement.Target(size.PositionAt(cell), move);
                if (!size.Contains(target))
                {
                    continue;
                }

                var next = size.IndexOf(target);
                if (previous[next] < 0 && !closed[next])
                {
                    previous[next] = cell;
                    queue.Enqueue(next);
                }
            }
        }

        return null;
    }

    /// <summary>For each cell whether there is a path to it from the start, which is in it too.</summary>
    /// <param name="closed">See <see cref="FindPath"/>.</param>
    public static bool[] FindReachableCells(GridSize size, bool[] closed, Position start, ImmutableArray<ActorAction> moves)
    {
        var reachable = new bool[size.CellCount];
        reachable[size.IndexOf(start)] = true;
        var queue = new Queue<Position>([start]);
        while (queue.TryDequeue(out var cell))
        {
            foreach (var move in moves)
            {
                var next = Movement.Target(cell, move);
                if (size.Contains(next) && !reachable[size.IndexOf(next)] && !closed[size.IndexOf(next)])
                {
                    reachable[size.IndexOf(next)] = true;
                    queue.Enqueue(next);
                }
            }
        }

        return reachable;
    }

    private static HashSet<int> CollectPath(int[] previous, int start, int goal)
    {
        var path = new HashSet<int> { start };
        for (var cell = goal; cell != start; cell = previous[cell])
        {
            path.Add(cell);
        }

        return path;
    }
}
