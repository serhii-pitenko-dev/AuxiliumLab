using AiSandBox.SharedKernel;

namespace AiSandBox.Decision.Domain;

/// <summary>The square of cells around an actor that a model gets. Cells outside the grid belong to it too.</summary>
/// <param name="Side">The number of cells on a side.</param>
internal readonly record struct InputWindow(int Left, int Bottom, int Side)
{
    /// <summary>The place of a cell in every group of the input, row by row from the lowest. -1: not in the window.</summary>
    public int IndexOf(Position cell)
    {
        var (column, row) = (cell.X - Left, cell.Y - Bottom);
        return column >= 0 && column < Side && row >= 0 && row < Side ? (row * Side) + column : -1;
    }
}
