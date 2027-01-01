using System.Globalization;

namespace AiSandBox.SharedKernel;

/// <summary>
/// How many enemies a map gets and has room for: the only calculation of both, for Simulation, Host and the UI. Whole numbers
/// only, so no binary fraction can change a result. The numbers are exact for every value within the limits and every size of a map.
/// </summary>
/// <param name="Way">What <paramref name="Value"/> means.</param>
/// <param name="Value">
/// 0 to 50, with at most <see cref="GetDecimals"/> decimals. 0: no enemies. Zeros at its end make no difference.
/// </param>
public sealed record EnemyAmount(EnemyWay Way, decimal Value)
{
    /// <summary>The most enemies on a map of any size. Most small maps have room for fewer, see <see cref="GetLimit"/>.</summary>
    public const int MaxCount = 50;

    public const decimal MaxValue = 50;

    /// <summary>Of the value in every way but the fixed number.</summary>
    public const int MaxDecimals = 2;

    private const long PartsOfOne = 100;

    public static EnemyAmount Fixed(int count) => new(EnemyWay.FixedNumber, count);

    /// <summary>The most decimals of a value: none in a fixed number.</summary>
    public static int GetDecimals(EnemyWay way) => way == EnemyWay.FixedNumber ? 0 : MaxDecimals;

    /// <summary>
    /// The most enemies that can be asked for on a generated map: those that have room, at most <see cref="MaxCount"/>. No promise
    /// for a single map: its blocks can leave less room, and then it gets fewer enemies.
    /// </summary>
    /// <param name="width">Of the map.</param>
    /// <param name="height">Of the map.</param>
    /// <param name="distance">The smallest one from an enemy to the hero, at least 1.</param>
    /// <param name="blockSharePercent">The share of the cells with a block, in whole percent.</param>
    public static int GetLimit(int width, int height, int distance, int blockSharePercent)
    {
        var cells = GetCells(width, height, distance);

        // With one row a block would close the only way to the exit, so there is none.
        var most = height > 1 ? cells - (cells * blockSharePercent / 100) : cells;
        return Math.Min(MaxCount, most);
    }

    /// <summary>
    /// The cells of a map without blocks in which an enemy can start, for the rows of hero and exit that leave the fewest. The hero
    /// starts in the first column, and the distance is the larger one of the two directions: all columns from it on count, and of
    /// the nearer ones the cells that are far enough above or below the hero. Without the cell of the exit.
    /// </summary>
    public static int GetCells(int width, int height, int distance)
    {
        var farColumns = Math.Max(0, width - distance) * height;
        var nearColumns = Math.Min(width, distance) * Math.Max(0, height - (2 * distance) + 1);
        return Math.Max(0, farColumns + nearColumns - 1);
    }

    /// <summary>
    /// The number for a map of this size, a half rounded up, and at least 1 when the value is above 0. Can be more than
    /// <see cref="GetLimit"/>: then the value is not possible on this map.
    /// </summary>
    public int GetCount(int width, int height) => GetCount(ToHundredths(Value), width, height);

    /// <summary>
    /// The largest value of this way that gives at most <paramref name="limit"/> enemies on a map of this size, with as many
    /// decimals as the way allows.
    /// </summary>
    /// <param name="width">Of the map.</param>
    /// <param name="height">Of the map.</param>
    /// <param name="limit">See <see cref="GetLimit"/>.</param>
    public decimal GetLargestValue(int width, int height, int limit)
    {
        // The number never falls when the value grows.
        var step = Way == EnemyWay.FixedNumber ? PartsOfOne : 1;
        var (possible, tooLarge) = (0L, (ToHundredths(MaxValue) / step) + 1);
        while (tooLarge - possible > 1)
        {
            var middle = (possible + tooLarge) / 2;
            (possible, tooLarge) = GetCount(middle * step, width, height) <= limit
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
