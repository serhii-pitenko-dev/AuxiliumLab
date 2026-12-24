using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// What an actor sees, by the second method of <c>vision-cases.md</c>: straight lines instead of a scan. It uses nothing of
/// the engine, so the two can be compared.
/// </summary>
/// <remarks>
/// A block is a diamond that touches the middles of the sides of its cell. The actor is in (0, 0), and the grid is turned so
/// that the target is in the row <c>depth</c> above it and at most as far to the side. A line goes through (slope * row, row)
/// with a slope from -1 to 1. It passes a diamond in (column, row) at the distance <c>column - slope * row</c> along the row:
/// below 1/2 it goes through the diamond, at 1/2 it touches it.
/// </remarks>
/// <param name="blocks">The cells with a block.</param>
internal sealed class LinesOfSight(int width, int height, IReadOnlySet<Position> blocks)
{
    /// <summary>Every cell that would be visible without a limit of the distance.</summary>
    public HashSet<Position> FindVisible(Position actor) =>
    [
        .. from x in Enumerable.Range(0, width)
           from y in Enumerable.Range(0, height)
           let cell = new Position(x, y)
           where cell == actor || IsVisible(actor, cell)
           select cell,
    ];

    private bool IsVisible(Position actor, Position target)
    {
        var (dx, dy) = (target.X - actor.X, target.Y - actor.Y);
        return (Math.Abs(dy) >= Math.Abs(dx) && IsVisible(actor, dx, Math.Abs(dy), Math.Sign(dy), isTurned: false))
            || (Math.Abs(dx) >= Math.Abs(dy) && IsVisible(actor, dy, Math.Abs(dx), Math.Sign(dx), isTurned: true));
    }

    private bool IsVisible(Position actor, int column, int depth, int direction, bool isTurned)
    {
        // Only a diamond that touches a line to the target cell counts, and only before the target.
        var between = new List<(int Column, int Row)>();
        for (var row = 1; row < depth; row++)
        {
            for (var side = -row - 1; side <= row + 1; side++)
            {
                if (HasBlock(side, row))
                {
                    between.Add((side, row));
                }
            }
        }

        if (!HasBlock(column, depth))
        {
            return IsFree(new Slope(column, depth), between);
        }

        // The middle line of the target cell, without its ends. The slopes at which a line begins to be free are the edges of
        // the diamonds, so one slope on each edge and one between each two of them stand for all.
        var (left, right) = (new Slope((2 * column) - 1, 2 * depth), new Slope((2 * column) + 1, 2 * depth));
        Slope[] edges =
        [
            .. between.SelectMany(block => new[]
                {
                    new Slope((2 * block.Column) - 1, 2 * block.Row), new Slope((2 * block.Column) + 1, 2 * block.Row),
                })
                .Concat([left, right, new Slope(-1, 1), new Slope(1, 1)])
                .Where(slope => slope.CompareTo(left) >= 0 && slope.CompareTo(right) <= 0)
                .Order(),
        ];
        return edges.Concat(edges.Zip(edges.Skip(1), Slope.Between))
            .Where(slope => slope.CompareTo(left) > 0 && slope.CompareTo(right) < 0
                && slope.CompareTo(new Slope(-1, 1)) >= 0 && slope.CompareTo(new Slope(1, 1)) <= 0)
            .Any(slope => IsFree(slope, between));

        bool HasBlock(int side, int row) => blocks.Contains(isTurned
            ? new Position(actor.X + (direction * row), actor.Y + side)
            : new Position(actor.X + side, actor.Y + (direction * row)));
    }

    /// <summary>The line goes through no diamond, and does not touch diamonds on both of its sides.</summary>
    private static bool IsFree(Slope slope, List<(int Column, int Row)> between)
    {
        var (touchesLeft, touchesRight) = (false, false);
        foreach (var (column, row) in between)
        {
            // Twice the distance, times the denominator, which is compared with twice 1/2.
            var distance = 2 * (((long)column * slope.Denominator) - ((long)slope.Numerator * row));
            if (Math.Abs(distance) < slope.Denominator)
            {
                return false;
            }

            touchesLeft |= distance == -slope.Denominator;
            touchesRight |= distance == slope.Denominator;
        }

        return !(touchesLeft && touchesRight);
    }

    /// <summary>Columns per row, with a positive denominator.</summary>
    private readonly record struct Slope(int Numerator, int Denominator) : IComparable<Slope>
    {
        public int CompareTo(Slope other) =>
            ((long)Numerator * other.Denominator).CompareTo((long)other.Numerator * Denominator);

        /// <summary>A fraction between two others, or the same one when they are equal.</summary>
        public static Slope Between(Slope first, Slope second) =>
            new(first.Numerator + second.Numerator, first.Denominator + second.Denominator);
    }
}
