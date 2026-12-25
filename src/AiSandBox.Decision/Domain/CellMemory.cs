using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>What one actor remembers of the grid in one episode. A new observation replaces what was known of its cells.</summary>
internal sealed class CellMemory(int width, int height)
{
    private readonly CellContent[] cells = new CellContent[width * height];

    // Used again for every search.
    private readonly Distances fromActor = new(width, height);
    private readonly Distances fromGoal = new(width, height);
    private readonly Queue<Position> waiting = new();

    private enum CellContent : byte
    {
        Unknown,
        Free,
        Block,
    }

    public int Width => width;

    /// <summary>Where the exit has been seen. Null: not yet.</summary>
    public Position? Exit { get; private set; }

    public bool Contains(Position cell) => cell.X >= 0 && cell.X < width && cell.Y >= 0 && cell.Y < height;

    /// <summary>False for a cell outside the grid.</summary>
    public bool IsUnknown(Position cell) => Contains(cell) && cells[IndexOf(cell)] == CellContent.Unknown;

    public void AddBlock(Position cell) => cells[IndexOf(cell)] = CellContent.Block;

    public void Add(Observation observation)
    {
        foreach (var (position, objects) in observation.VisibleCells)
        {
            var isBlock = false;
            foreach (var item in objects)
            {
                isBlock |= !item.Passable;
                if (item.Kind == GridObjectKind.Exit)
                {
                    Exit = position;
                }
            }

            cells[IndexOf(position)] = isBlock ? CellContent.Block : CellContent.Free;
        }

        // The actor itself is not passable, but it is no block for itself.
        cells[IndexOf(observation.Position)] = CellContent.Free;
    }

    /// <summary>Valid until the next call.</summary>
    public Distances FindDistancesFromActor(Position actor) => FindDistances(actor, fromActor);

    /// <summary>Valid until the next call.</summary>
    public Distances FindDistancesFromGoal(Position goal) => FindDistances(goal, fromGoal);

    /// <summary>
    /// The open cells with the greatest X: reachable free cells with an unknown neighbour. Empty when there is no open cell.
    /// </summary>
    public List<Position> FindRightmostOpenCells(Distances distances)
    {
        var found = new List<Position>();
        for (var x = width - 1; x >= 0 && found.Count == 0; x--)
        {
            for (var y = 0; y < height; y++)
            {
                var cell = new Position(x, y);
                if (distances[cell] is not null && HasUnknownNeighbour(cell))
                {
                    found.Add(cell);
                }
            }
        }

        return found;
    }

    private Distances FindDistances(Position start, Distances distances)
    {
        distances.Clear();
        distances[start] = 0;
        waiting.Enqueue(start);
        while (waiting.TryDequeue(out var cell))
        {
            var next = distances[cell] + 1;
            for (var y = Math.Max(cell.Y - 1, 0); y <= Math.Min(cell.Y + 1, height - 1); y++)
            {
                for (var x = Math.Max(cell.X - 1, 0); x <= Math.Min(cell.X + 1, width - 1); x++)
                {
                    var neighbour = new Position(x, y);
                    if (cells[IndexOf(neighbour)] == CellContent.Free && distances[neighbour] is null)
                    {
                        distances[neighbour] = next;
                        waiting.Enqueue(neighbour);
                    }
                }
            }
        }

        return distances;
    }

    private bool HasUnknownNeighbour(Position cell)
    {
        for (var y = cell.Y - 1; y <= cell.Y + 1; y++)
        {
            for (var x = cell.X - 1; x <= cell.X + 1; x++)
            {
                if (IsUnknown(new Position(x, y)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private int IndexOf(Position cell) => (cell.Y * width) + cell.X;
}
