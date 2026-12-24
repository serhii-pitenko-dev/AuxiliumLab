using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

internal static class MapGenerator
{
    // The other sequences belong to the brains: the ids of the actors, which start from 1.
    private const ulong MapSequence = 0;

    /// <summary>
    /// Generates the world of a seed. There is always a path from the actor to the exit, also without diagonal moves.
    /// </summary>
    /// <remarks>
    /// The order of the random draws is part of what a seed means: the actor's row, the exit's row, the shuffle of the
    /// other cells. Changing it gives other maps for the same seeds.
    /// </remarks>
    public static WorldState Generate(MapSettings settings, long seed)
    {
        var size = new GridSize(settings.Width, settings.Height);
        var random = new Pcg32(unchecked((ulong)seed), MapSequence);
        var actor = new Position(0, (int)random.Next((uint)size.Height));
        var exit = new Position(size.Width - 1, (int)random.Next((uint)size.Height));
        var otherCells = Enumerable.Range(0, size.CellCount)
            .Where(cell => cell != size.IndexOf(actor) && cell != size.IndexOf(exit))
            .ToArray();
        Shuffle(otherCells, random);

        var objects = new List<GridObjectState>
        {
            new(GridObjectKind.Actor, 1, actor),
            new(GridObjectKind.Exit, 2, exit),
        };
        var targetBlockCount = otherCells.Length * settings.BlockSharePercent / 100;
        foreach (var cell in ChooseBlocks(size, actor, exit, otherCells).Take(targetBlockCount))
        {
            objects.Add(new(GridObjectKind.Block, objects.Count + 1, size.PositionAt(cell)));
        }

        return new WorldState(size.Width, size.Height, objects.AsReadOnly());
    }

    /// <summary>Fisher-Yates, from the last element to the first.</summary>
    private static void Shuffle(int[] cells, Pcg32 random)
    {
        for (var last = cells.Length - 1; last > 0; last--)
        {
            var other = (int)random.Next((uint)last + 1);
            (cells[last], cells[other]) = (cells[other], cells[last]);
        }
    }

    /// <summary>Tries each cell once and returns those that can take a block without closing the last straight path.</summary>
    private static IEnumerable<int> ChooseBlocks(GridSize size, Position actor, Position exit, int[] cells)
    {
        var closed = new bool[size.CellCount];
        var path = PathSearch.FindPath(size, closed, actor, exit, Movement.Straight)!;
        foreach (var cell in cells)
        {
            closed[cell] = true;

            // A block outside the known path leaves that path open, so only a cell on it needs a new search.
            if (path.Contains(cell))
            {
                var otherPath = PathSearch.FindPath(size, closed, actor, exit, Movement.Straight);
                if (otherPath is null)
                {
                    closed[cell] = false;
                    continue;
                }

                path = otherPath;
            }

            yield return cell;
        }
    }
}
