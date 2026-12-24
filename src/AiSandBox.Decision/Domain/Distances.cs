using AiSandBox.SharedKernel;

namespace AiSandBox.Decision.Domain;

/// <summary>For every cell of the grid the number of moves from one cell, over remembered free cells.</summary>
internal sealed class Distances(int width, int height)
{
    private const int Unreachable = -1;

    private readonly int[] moves = new int[width * height];

    /// <summary>Null: not reachable.</summary>
    public int? this[Position cell]
    {
        get => moves[(cell.Y * width) + cell.X] is var count and not Unreachable ? count : null;
        set => moves[(cell.Y * width) + cell.X] = value ?? Unreachable;
    }

    public void Clear() => Array.Fill(moves, Unreachable);
}
