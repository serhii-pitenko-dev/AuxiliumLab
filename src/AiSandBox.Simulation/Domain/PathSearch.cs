using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

internal static class PathSearch
{
    private static readonly ActorAction[] Moves =
        [ActorAction.Up, ActorAction.Down, ActorAction.Left, ActorAction.Right];

    /// <summary>
    /// Finds a shortest path in the four move directions. Returns the indexes of its cells with both ends, or null when
    /// there is no path. <paramref name="closed"/> tells for each cell whether it cannot be entered.
    /// </summary>
    public static HashSet<int>? FindPath(GridSize size, bool[] closed, Position start, Position goal)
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

            foreach (var move in Moves)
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
