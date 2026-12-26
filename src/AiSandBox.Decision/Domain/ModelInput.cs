using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// What a model gets for a decision, and what it is made from: the memory of one actor in one episode (spec 0013, requirement 7,
/// and spec 0014, requirement 13). Version 2 has two more groups of cells than version 1, for the other actors. Whoever changes
/// the numbers or their order makes a new <see cref="ModelInputVersion"/>: saved models need the old ones.
/// </summary>
internal sealed class ModelInput : IModelInput
{
    /// <summary>
    /// Per cell of the window, in both versions. Each is a group of its own: all cells of one, then all cells of the next.
    /// </summary>
    private const int CellValues = 5;

    /// <summary>The groups for the opponents and the mates, only in version 2.</summary>
    private const int ActorValues = 2;

    private const int OtherValues = 6;

    /// <summary>
    /// Width and height are divided by it. A part of the input that every saved model has learned with, so it is not a limit of
    /// the grid: a wider one gives a number above 1.
    /// </summary>
    private const float SizeUnit = 100;

    private readonly int size;
    private readonly int visionRadius;
    private readonly int actorSpeed;

    /// <summary>Null in version 1.</summary>
    private readonly SeenActors? others;

    /// <summary>What is known of every cell of the grid. Null before the first observation, which has its size.</summary>
    private CellFacts[]? memory;

    /// <param name="version">Version 1 is only for the hero: there were no enemies.</param>
    /// <param name="visionRadius">At least 1.</param>
    public ModelInput(int version, ActorSide side, int visionRadius, int actorSpeed)
    {
        size = GetSize(version, visionRadius);
        this.visionRadius = visionRadius;
        this.actorSpeed = actorSpeed;
        if (version == ModelInputVersion.WithEnemies)
        {
            others = new SeenActors(side, actorSpeed);
        }
        else if (side != ActorSide.Hero)
        {
            throw new ArgumentException($"Version {version} of the input is only for the hero.", nameof(side));
        }
    }

    [Flags]
    private enum CellFacts : byte
    {
        None = 0,

        /// <summary>It has been seen.</summary>
        Known = 1,
        Block = 2,
        Exit = 4,

        /// <summary>The actor has been there.</summary>
        Visited = 8,
    }

    public static bool IsKnown(int version) => version is ModelInputVersion.WithoutEnemies or ModelInputVersion.WithEnemies;

    public static int GetSize(int version, int visionRadius)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(visionRadius, 1);
        if (!IsKnown(version))
        {
            throw new ArgumentOutOfRangeException(nameof(version), version, "Unknown version of the input.");
        }

        var side = GetSide(visionRadius);
        var cellValues = version == ModelInputVersion.WithEnemies ? CellValues + ActorValues : CellValues;
        return (cellValues * side * side) + OtherValues;
    }

    public void Write(Observation observation, Span<float> input)
    {
        if (input.Length != size)
        {
            throw new ArgumentException($"The input has {input.Length} numbers, but must have {size}.", nameof(input));
        }

        memory ??= new CellFacts[observation.GridWidth * observation.GridHeight];
        input.Clear();

        var side = GetSide(visionRadius);
        var cells = side * side;
        var blocked = input[..cells];
        var exit = input.Slice(cells, cells);
        var known = input.Slice(2 * cells, cells);
        var visible = input.Slice(3 * cells, cells);
        var visited = input.Slice(4 * cells, cells);
        var (width, height) = (observation.GridWidth, observation.GridHeight);
        var (left, bottom) = (observation.Position.X - visionRadius, observation.Position.Y - visionRadius);
        var window = new InputWindow(left, bottom, side);

        var visibleCells = observation.VisibleCells;
        for (var index = 0; index < visibleCells.Count; index++)
        {
            var (position, objects) = visibleCells[index];
            ref var facts = ref memory[(position.Y * width) + position.X];
            facts = (facts & CellFacts.Visited) | CellFacts.Known | GetContent(objects);
            if (window.IndexOf(position) is >= 0 and var place)
            {
                visible[place] = 1;
            }
        }

        memory[(observation.Position.Y * width) + observation.Position.X] |= CellFacts.Visited;

        if (others is not null)
        {
            // Before the cells outside the grid are marked as visible.
            others.Add(observation, window, visible);
            others.Write(window, input.Slice(CellValues * cells, cells), input.Slice((CellValues + 1) * cells, cells));
        }

        var cell = 0;
        for (var y = bottom; y < bottom + side; y++)
        {
            for (var x = left; x < left + side; x++, cell++)
            {
                if (x < 0 || x >= width || y < 0 || y >= height)
                {
                    blocked[cell] = known[cell] = visible[cell] = 1;
                    continue;
                }

                var facts = memory[(y * width) + x];
                blocked[cell] = ToNumber(facts, CellFacts.Block);
                exit[cell] = ToNumber(facts, CellFacts.Exit);
                known[cell] = ToNumber(facts, CellFacts.Known);
                visited[cell] = ToNumber(facts, CellFacts.Visited);
            }
        }

        var last = input[^OtherValues..];
        last[0] = (float)observation.Position.X / width;
        last[1] = (float)observation.Position.Y / height;
        last[2] = width / SizeUnit;
        last[3] = height / SizeUnit;
        last[4] = (float)observation.StepsLeftInTurn / actorSpeed;
        last[5] = observation.PreviousResult == StepResult.Blocked ? 1 : 0;
    }

    /// <summary>The number of cells on a side of the window.</summary>
    private static int GetSide(int visionRadius) => (2 * visionRadius) + 1;

    private static CellFacts GetContent(IReadOnlyList<VisibleObject> objects)
    {
        var content = CellFacts.None;
        for (var index = 0; index < objects.Count; index++)
        {
            content |= objects[index].Kind switch
            {
                GridObjectKind.Block => CellFacts.Block,
                GridObjectKind.Exit => CellFacts.Exit,
                _ => CellFacts.None,
            };
        }

        return content;
    }

    private static float ToNumber(CellFacts facts, CellFacts wanted) => (facts & wanted) == 0 ? 0 : 1;
}
