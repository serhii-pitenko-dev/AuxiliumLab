namespace AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

/// <summary>The range of an axis: which value is where, and at which values there is a line of the grid.</summary>
/// <param name="Min">At the beginning of the axis.</param>
/// <param name="Max">At its end, larger than <paramref name="Min"/>.</param>
/// <param name="Step">Between two lines of the grid, which are at its multiples.</param>
public sealed record ChartScale(double Min, double Max, double Step)
{
    private const long MillisecondsPerDay = 86_400_000;

    /// <summary>What is at most this part of a step away from a multiple of it is on it: 0.3 / 0.1 is less than 3.</summary>
    private const double Tolerance = 1e-9;

    /// <summary>Steps that people count time in, in milliseconds. Shorter and longer ones are 1, 2 or 5 times a power of 10.</summary>
    private static readonly long[] TimeSteps =
    [
        1_000, 2_000, 5_000, 10_000, 15_000, 30_000, 60_000, 120_000, 300_000, 600_000, 900_000, 1_800_000, 3_600_000, 7_200_000,
        10_800_000, 21_600_000, 43_200_000, MillisecondsPerDay,
    ];

    /// <summary>From 0 to the largest value, for counts.</summary>
    /// <param name="max">The largest value. When it is 0, the axis goes to 1.</param>
    /// <param name="steps">About how many steps there is room for.</param>
    public static ChartScale FromZero(double max, int steps)
    {
        var end = max > 0 ? max : 1;
        return new ChartScale(0, end, Math.Max(1, GetNiceStep(end / steps)));
    }

    /// <summary>The same for milliseconds, with steps of whole seconds, minutes, hours or days.</summary>
    public static ChartScale TimeFromZero(double max, int steps)
    {
        var end = max > 0 ? max : 1;
        var step = end / steps;
        return new ChartScale(0, end, step switch
        {
            <= 500 => GetNiceStep(step),
            <= MillisecondsPerDay => TimeSteps.First(candidate => candidate >= step),
            _ => GetNiceStep(step / MillisecondsPerDay) * MillisecondsPerDay,
        });
    }

    /// <summary>From the lowest to the highest value, both rounded to a line of the grid.</summary>
    public static ChartScale Fit(double min, double max, int steps)
    {
        if (max - min <= Tolerance * Math.Max(Math.Abs(min), Math.Abs(max)))
        {
            // One value has no range of its own. It is drawn in the middle.
            var room = min == 0 ? 1 : 0.1 * Math.Abs(min);
            (min, max) = (min - room, max + room);
        }

        var step = GetNiceStep((max - min) / steps);
        return new ChartScale(
            Math.Floor((min / step) + Tolerance) * step, Math.Ceiling((max / step) - Tolerance) * step, step);
    }

    /// <summary>The values with a line of the grid, from the lowest.</summary>
    public IReadOnlyList<double> GetTicks()
    {
        var first = Math.Ceiling((Min / Step) - Tolerance);
        var last = Math.Floor((Max / Step) + Tolerance);
        return [.. Enumerable.Range(0, (int)(last - first) + 1).Select(number => (first + number) * Step)];
    }

    /// <summary>From the beginning of the axis. A value outside of the range is on its edge.</summary>
    /// <param name="value">Not NaN.</param>
    /// <param name="length">Of the axis.</param>
    public double GetPosition(double value, double length) => (Math.Clamp(value, Min, Max) - Min) / (Max - Min) * length;

    /// <summary>1, 2 or 5 times a power of 10, not less than the given one.</summary>
    private static double GetNiceStep(double step)
    {
        var power = Math.Pow(10, Math.Floor(Math.Log10(step)));
        return (step / power) switch
        {
            <= 1 + Tolerance => power,
            <= 2 + Tolerance => 2 * power,
            <= 5 + Tolerance => 5 * power,
            _ => 10 * power,
        };
    }
}
