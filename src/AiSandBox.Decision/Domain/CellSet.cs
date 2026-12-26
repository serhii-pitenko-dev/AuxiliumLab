using AiSandBox.SharedKernel;

namespace AiSandBox.Decision.Domain;

/// <summary>Some cells of the grid. Can be filled anew for every step: clearing costs only as much as there is in it.</summary>
internal sealed class CellSet(int width, int height)
{
    private readonly bool[] contained = new bool[width * height];
    private readonly List<int> added = [];

    /// <param name="cell">Inside the grid.</param>
    public bool Contains(Position cell) => contained[(cell.Y * width) + cell.X];

    /// <summary>Adds all cells up to this distance, counted as max(|dx|, |dy|), that are inside the grid.</summary>
    public void Add(Position center, int distance = 0)
    {
        for (var y = Math.Max(center.Y - distance, 0); y <= Math.Min(center.Y + distance, height - 1); y++)
        {
            for (var x = Math.Max(center.X - distance, 0); x <= Math.Min(center.X + distance, width - 1); x++)
            {
                var cell = (y * width) + x;
                if (!contained[cell])
                {
                    contained[cell] = true;
                    added.Add(cell);
                }
            }
        }
    }

    public void Clear()
    {
        foreach (var cell in added)
        {
            contained[cell] = false;
        }

        added.Clear();
    }
}
