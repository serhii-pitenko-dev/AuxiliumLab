using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// What a model gets for a decision, and what it is made from: the memory of one actor in one episode (spec 0013,
/// requirement 7). Whoever changes the numbers or their order raises <see cref="Version"/>.
/// </summary>
/// <param name="visionRadius">At least 1.</param>
internal sealed class ModelInput(int visionRadius, int actorSpeed) : IModelInput
{
    public const int Version = 1;

    /// <summary>Per cell of the window. Each is a group of its own: all cells of one, then all cells of the next.</summary>
    private const int CellValues = 5;

    private const int OtherValues = 6;

    /// <summary>
    /// Width and height are divided by it. A part of the input that every saved model has learned with, so it is not a limit of
    /// the grid: a wider one gives a number above 1.
    /// </summary>
    private const float SizeUnit = 100;

    private readonly int size = GetSize(visionRadius);

    /// <summary>What is known of every cell of the grid. Null before the first observation, which has its size.</summary>
    private CellFacts[]? memory;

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

    public static int GetSize(int visionRadius)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(visionRadius, 1);
        var side = GetSide(visionRadius);
        return (CellValues * side * side) + OtherValues;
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

        var visibleCells = observation.VisibleCells;
        for (var index = 0; index < visibleCells.Count; index++)
        {
            var (position, objects) = visibleCells[index];
            ref var facts = ref memory[(position.Y * width) + position.X];
            facts = (facts & CellFacts.Visited) | CellFacts.Known | GetContent(objects);
            var (column, row) = (position.X - left, position.Y - bottom);
            if (column >= 0 && column < side && row >= 0 && row < side)
            {
                visible[(row * side) + column] = 1;
            }
        }

        memory[(observation.Position.Y * width) + observation.Position.X] |= CellFacts.Visited;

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

        var others = input[(CellValues * cells)..];
        others[0] = (float)observation.Position.X / width;
        others[1] = (float)observation.Position.Y / height;
        others[2] = width / SizeUnit;
        others[3] = height / SizeUnit;
        others[4] = (float)observation.StepsLeftInTurn / actorSpeed;
        others[5] = observation.PreviousResult == StepResult.Blocked ? 1 : 0;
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
