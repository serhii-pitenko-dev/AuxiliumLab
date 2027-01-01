using System.Globalization;

namespace AiSandBox.SharedKernel;

/// <summary>
/// How many enemies a map gets: the only calculation of it, for Simulation, Host and the UI. Whole numbers only, so no binary
/// fraction can change a result. The numbers are exact for every value within the limits and every size of a map.
/// </summary>
/// <param name="Way">What <paramref name="Value"/> means.</param>
/// <param name="Value">
/// 0 to 50, with at most <see cref="GetDecimals"/> decimals. 0: no enemies. Zeros at its end make no difference.
/// </param>
public sealed record EnemyAmount(EnemyWay Way, decimal Value)
{
    /// <summary>The most enemies on a map.</summary>
    public const int MaxCount = 50;

    public const decimal MaxValue = 50;

    /// <summary>Of the value in every way but the fixed number.</summary>
    public const int MaxDecimals = 2;

    private const long PartsOfOne = 100;

    public static EnemyAmount Fixed(int count) => new(EnemyWay.FixedNumber, count);

    /// <summary>The most decimals of a value: none in a fixed number.</summary>
    public static int GetDecimals(EnemyWay way) => way == EnemyWay.FixedNumber ? 0 : MaxDecimals;

    /// <summary>
    /// The number for a map of this size, a half rounded up, and at least 1 when the value is above 0. Can be more than
    /// <see cref="MaxCount"/>: then the value is not possible on this map.
    /// </summary>
    public int GetCount(int width, int height) => GetCount(ToHundredths(Value), width, height);

    /// <summary>
    /// The largest value of this way that gives at most <see cref="MaxCount"/> enemies on a map of this size, with as many decimals
    /// as the way allows.
    /// </summary>
    public decimal GetLargestValue(int width, int height)
    {
        // The number never falls when the value grows.
        var step = Way == EnemyWay.FixedNumber ? PartsOfOne : 1;
        var (possible, tooLarge) = (0L, (ToHundredths(MaxValue) / step) + 1);
        while (tooLarge - possible > 1)
        {
            var middle = (possible + tooLarge) / 2;
            (possible, tooLarge) = GetCount(middle * step, width, height) <= MaxCount
                ? (middle, tooLarge)
                : (possible, middle);
        }

        return (decimal)(possible * step) / PartsOfOne;
    }

    /// <summary>For a name: 3, 3%, 3a (by area), 3s (by side).</summary>
    public string ToShortText() => Value.ToString("0.##", CultureInfo.InvariantCulture) + Way switch
    {
        EnemyWay.FixedNumber => "",
        EnemyWay.PercentOfCells => "%",
        EnemyWay.Per10x10ByArea => "a",
        EnemyWay.Per10x10BySide => "s",
        _ => throw UnknownWay(),
    };

    private static long ToHundredths(decimal value) => (long)(value * PartsOfOne);

    private int GetCount(long hundredths, int width, int height)
    {
        if (hundredths <= 0)
        {
            return 0;
        }

        var cells = (long)width * height;
        return Way switch
        {
            EnemyWay.FixedNumber => (int)(hundredths / PartsOfOne),
            EnemyWay.PercentOfCells or EnemyWay.Per10x10ByArea => (int)Math.Max(1, ((hundredths * cells) + 5000) / 10_000),
            EnemyWay.Per10x10BySide => GetCountBySide(hundredths, cells),
            _ => throw UnknownWay(),
        };
    }

    /// <summary>
    /// The largest n that is 1 or has (20n - 10)² &lt;= 4 x value² x cells. With the value in hundredths that is
    /// (1000n - 500)² &lt;= hundredths² x cells, at most 3.75 x 10^11.
    /// </summary>
    private static int GetCountBySide(long hundredths, long cells)
    {
        var limit = hundredths * hundredths * cells;
        var count = 1;
        while (Square((1000L * (count + 1)) - 500) <= limit)
        {
            count++;
        }

        return count;

        static long Square(long number) => number * number;
    }

    private InvalidOperationException UnknownWay() => new($"The way {Way} is not known.");
}
