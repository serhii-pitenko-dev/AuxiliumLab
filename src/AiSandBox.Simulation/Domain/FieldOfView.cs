using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The one place that knows which cells an actor sees: symmetric shadowcasting (https://www.albertford.com/shadowcasting/)
/// within a circle, with whole numbers only.
/// </summary>
internal static class FieldOfView
{
    /// <summary>For each cell of the grid whether something in it cannot be seen through.</summary>
    public static bool[] FindOpaqueCells(GridSize size, IEnumerable<GridObject> objects)
    {
        var opaque = new bool[size.CellCount];
        foreach (var item in objects)
        {
            opaque[size.IndexOf(item.Position)] |= !item.Transparent;
        }

        return opaque;
    }

    /// <summary>Returns the indexes of the visible cells in ascending order, always with the actor's own one.</summary>
    /// <param name="opaque">See <see cref="FindOpaqueCells"/>.</param>
    /// <param name="radius">
    /// At least 0. <see cref="EpisodeLimits.WholeMapVision"/> is not a radius: the caller handles it.
    /// </param>
    public static int[] FindVisibleCells(GridSize size, bool[] opaque, Position actor, int radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        var scan = new Scan(opaque, new bool[size.CellCount], size.IndexOf(actor), radius);
        var (left, right) = (actor.X, size.Width - 1 - actor.X);
        var (below, above) = (actor.Y, size.Height - 1 - actor.Y);
        scan.Run(new Quadrant(NextRow: size.Width, NextColumn: 1, Rows: above, Before: left, After: right));
        scan.Run(new Quadrant(NextRow: -size.Width, NextColumn: 1, Rows: below, Before: left, After: right));
        scan.Run(new Quadrant(NextRow: 1, NextColumn: size.Width, Rows: right, Before: below, After: above));
        scan.Run(new Quadrant(NextRow: -1, NextColumn: size.Width, Rows: left, Before: below, After: above));
        return scan.GetVisible();
    }

    /// <summary>The cells as runs by row and column, each as long as possible.</summary>
    /// <param name="cells">Indexes in ascending order.</param>
    public static IReadOnlyList<CellRun> ToRuns(GridSize size, int[] cells)
    {
        var runs = new List<CellRun>();
        foreach (var cell in cells)
        {
            var (x, y) = size.PositionAt(cell);
            if (runs is [.., var last] && last.Y == y && last.To == x - 1)
            {
                runs[^1] = last with { To = x };
            }
            else
            {
                runs.Add(new CellRun(y, x, x));
            }
        }

        return runs.AsReadOnly();
    }

    /// <summary>A quarter of the view. Its rows go away from the actor; column 0 is straight ahead.</summary>
    /// <param name="NextRow">What the index of a cell grows by from row to row.</param>
    /// <param name="NextColumn">What it grows by from column to column.</param>
    /// <param name="Rows">The number of rows up to the edge of the grid.</param>
    /// <param name="Before">The number of columns below 0.</param>
    /// <param name="After">The number of columns above 0.</param>
    private readonly record struct Quadrant(int NextRow, int NextColumn, int Rows, int Before, int After);

    /// <summary>Columns per row: a fraction with a positive denominator.</summary>
    private readonly record struct Slope(int Numerator, int Denominator)
    {
        /// <summary>The slope at the left side of a cell.</summary>
        public static Slope LeftOf(int depth, int column) => new((2 * column) - 1, 2 * depth);

        /// <summary>The first column of a row that starts at this slope: floor(depth * slope + 1/2).</summary>
        public int GetFirstColumn(int depth) =>
            DivideDown((2 * depth * Numerator) + Denominator, 2 * Denominator);

        /// <summary>The last column of a row that ends at this slope: ceiling(depth * slope - 1/2).</summary>
        public int GetLastColumn(int depth) =>
            -DivideDown(Denominator - (2 * depth * Numerator), 2 * Denominator);

        /// <summary>Below 0 when the center of the cell is on the left of the slope, 0 when it is on it.</summary>
        public int Compare(int depth, int column) => (column * Denominator) - (depth * Numerator);

        /// <summary>Rounds down also below 0, where the division of C# rounds up.</summary>
        private static int DivideDown(int value, int divisor) =>
            (value / divisor) - (value % divisor < 0 ? 1 : 0);
    }

    /// <summary>One calculation.</summary>
    /// <param name="visible">For each cell of the grid, at first all false.</param>
    private sealed class Scan(bool[] opaque, bool[] visible, int actorCell, int radius)
    {
        private int count;

        public void Run(Quadrant quadrant) => ScanRows(quadrant, depth: 1, new Slope(-1, 1), new Slope(1, 1));

        public int[] GetVisible()
        {
            Show(actorCell);
            var cells = new int[count];
            for (int cell = 0, found = 0; found < count; cell++)
            {
                if (visible[cell])
                {
                    cells[found++] = cell;
                }
            }

            return cells;
        }

        /// <summary>
        /// The rows from <paramref name="depth"/> on between two slopes. A block divides the range: the part before it is
        /// scanned by a call of its own, so there are never more calls inside each other than rows.
        /// </summary>
        private void ScanRows(Quadrant quadrant, int depth, Slope start, Slope end)
        {
            for (; depth <= Math.Min(radius, quadrant.Rows); depth++)
            {
                // What is beside the circle or the grid can only hide cells that are beside it too, so it is left out.
                var side = GetHalfWidthOfCircle(depth);
                var first = Math.Max(start.GetFirstColumn(depth), -Math.Min(side, quadrant.Before));
                var last = Math.Min(end.GetLastColumn(depth), Math.Min(side, quadrant.After));
                bool? wasOpaque = null;
                for (var column = first; column <= last; column++)
                {
                    var cell = actorCell + (depth * quadrant.NextRow) + (column * quadrant.NextColumn);
                    var isOpaque = opaque[cell];
                    if (isOpaque || (start.Compare(depth, column) >= 0 && end.Compare(depth, column) <= 0))
                    {
                        Show(cell);
                    }

                    if (wasOpaque is true && !isOpaque)
                    {
                        start = Slope.LeftOf(depth, column);
                    }
                    else if (wasOpaque is false && isOpaque)
                    {
                        ScanRows(quadrant, depth + 1, start, Slope.LeftOf(depth, column));
                    }

                    wasOpaque = isOpaque;
                }

                // Nothing goes on behind an empty row or one that ends with a block.
                if (wasOpaque is not false)
                {
                    return;
                }
            }
        }

        /// <summary>The largest column of the row that is within the circle.</summary>
        private int GetHalfWidthOfCircle(int depth)
        {
            var column = depth;
            while ((column * column) + (depth * depth) > radius * radius)
            {
                column--;
            }

            return column;
        }

        /// <summary>The diagonals belong to two quadrants, so a cell can come twice.</summary>
        private void Show(int cell)
        {
            if (!visible[cell])
            {
                visible[cell] = true;
                count++;
            }
        }
    }
}
