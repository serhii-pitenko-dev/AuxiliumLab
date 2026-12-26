using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>What one actor remembers of the grid in one episode. A new observation replaces what was known of its cells.</summary>
/// <param name="unknownIsFree">Whether a path can go through cells that were never seen.</param>
internal sealed class CellMemory(int width, int height, bool unknownIsFree = false)
{
    private readonly CellContent[] cells = new CellContent[width * height];

    // Used again for every search.
    private readonly Distances fromActor = new(width, height);
    private readonly Distances fromGoal = new(width, height);
    private readonly Queue<Position> waiting = new();

    private readonly List<(GridObjectKind Kind, Position Position)> visibleActors = [];

    private enum CellContent : byte
    {
        Unknown,
        Free,
        Block,
    }

    public int Width => width;

    public int Height => height;

    /// <summary>Where the exit has been seen. Null: not yet.</summary>
    public Position? Exit { get; private set; }

    /// <summary>The other actors in the last observation. Only seen, not remembered: their cells are free.</summary>
    public IReadOnlyList<(GridObjectKind Kind, Position Position)> VisibleActors => visibleActors;

    public bool Contains(Position cell) => cell.X >= 0 && cell.X < width && cell.Y >= 0 && cell.Y < height;

    /// <summary>False for a cell outside the grid.</summary>
    public bool IsUnknown(Position cell) => Contains(cell) && cells[IndexOf(cell)] == CellContent.Unknown;

    public void AddBlock(Position cell) => cells[IndexOf(cell)] = CellContent.Block;

    public void Add(Observation observation)
    {
        visibleActors.Clear();
        foreach (var (position, objects) in observation.VisibleCells)
        {
            var isBlock = false;
            foreach (var item in objects)
            {
                switch (item.Kind)
                {
                    case GridObjectKind.Block:
                        isBlock = true;
                        break;
                    case GridObjectKind.Exit:
                        Exit = position;
                        break;
                    case GridObjectKind.Actor or GridObjectKind.Enemy when position != observation.Position:
                        visibleActors.Add((item.Kind, position));
                        break;
                }
            }

            cells[IndexOf(position)] = isBlock ? CellContent.Block : CellContent.Free;
        }

        // Also when the observation does not list it.
        cells[IndexOf(observation.Position)] = CellContent.Free;
    }

    /// <summary>Valid until the next call.</summary>
    /// <param name="closed">Cells that no path can enter, besides the blocks.</param>
    public Distances FindDistancesFromActor(Position actor, CellSet? closed = null) =>
        FindDistances([actor], fromActor, closed);

    /// <summary>Valid until the next call of this method or <see cref="FindDistancesFromNearest"/>.</summary>
    /// <param name="closed">See <see cref="FindDistancesFromActor"/>.</param>
    /// <param name="until">Only the cells nearer than this one, and itself, are needed. Null: all.</param>
    public Distances FindDistancesFromGoal(Position goal, CellSet? closed = null, Position? until = null) =>
        FindDistances([goal], fromGoal, closed, until);

    /// <summary>For every cell the distance from the nearest of these. Valid as long as that from a goal.</summary>
    public Distances FindDistancesFromNearest(ReadOnlySpan<Position> goals) => FindDistances(goals, fromGoal, closed: null);

    /// <param name="cell">Inside the grid.</param>
    public bool IsFree(Position cell) =>
        cells[IndexOf(cell)] is var content && (content == CellContent.Free || (unknownIsFree && content == CellContent.Unknown));

    /// <summary>
    /// The open cells with the greatest X: reachable free cells with an unknown neighbour. Empty when there is no open cell.
    /// </summary>
    /// <param name="closed">An unknown neighbour in one of these does not count.</param>
    public List<Position> FindRightmostOpenCells(Distances distances, CellSet? closed = null)
    {
        var found = new List<Position>();
        for (var x = width - 1; x >= 0 && found.Count == 0; x--)
        {
            for (var y = 0; y < height; y++)
            {
                var cell = new Position(x, y);
                if (distances[cell] is not null && HasUnknownNeighbour(cell, closed))
                {
                    found.Add(cell);
                }
            }
        }

        return found;
    }

    private Distances FindDistances(
        ReadOnlySpan<Position> starts, Distances distances, CellSet? closed, Position? until = null)
    {
        distances.Clear();
        waiting.Clear();
        foreach (var start in starts)
        {
            distances[start] = 0;
            waiting.Enqueue(start);
        }

        // Cells come in the order of their distance: when one is known, all nearer ones are too.
        while ((until is not { } last || distances[last] is null) && waiting.TryDequeue(out var cell))
        {
            var next = distances[cell] + 1;
            for (var y = Math.Max(cell.Y - 1, 0); y <= Math.Min(cell.Y + 1, height - 1); y++)
            {
                for (var x = Math.Max(cell.X - 1, 0); x <= Math.Min(cell.X + 1, width - 1); x++)
                {
                    var neighbour = new Position(x, y);
                    if (distances[neighbour] is null && IsFree(neighbour) && closed?.Contains(neighbour) is not true)
                    {
                        distances[neighbour] = next;
                        waiting.Enqueue(neighbour);
                    }
                }
            }
        }

        return distances;
    }

    private bool HasUnknownNeighbour(Position cell, CellSet? closed)
    {
        for (var y = cell.Y - 1; y <= cell.Y + 1; y++)
        {
            for (var x = cell.X - 1; x <= cell.X + 1; x++)
            {
                var neighbour = new Position(x, y);
                if (IsUnknown(neighbour) && closed?.Contains(neighbour) is not true)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private int IndexOf(Position cell) => (cell.Y * width) + cell.X;
}
