namespace AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

/// <summary>
/// The colours of trainings and of pairs of brains. The order is checked for neighbours, also for colour-blind people. After the
/// 10 colours come the same with a hatching.
/// </summary>
public static class ChartColors
{
    private static readonly string[] Colors =
    [
        "#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647", "#0092b3", "#9c4a00",
    ];

    /// <summary>Without hatching, with a diagonal one, with a crossed one.</summary>
    private const int Hatchings = 3;

    public static int Count => Colors.Length;

    /// <summary>With the hatchings.</summary>
    public static int FillCount => Hatchings * Count;

    /// <summary>The first number that is not used.</summary>
    public static int GetFree(IEnumerable<int> used)
    {
        var taken = used.ToHashSet();
        return Enumerable.Range(0, FillCount).First(number => !taken.Contains(number));
    }

    /// <param name="number">From 0, less than <see cref="FillCount"/>.</param>
    public static string GetColor(int number) => Colors[number % Count];

    public static bool IsHatched(int number) => number >= Count;

    public static bool IsCrossed(int number) => number >= 2 * Count;

    /// <summary>For the attribute <c>fill</c>. The hatchings are in <see cref="ChartHatchings"/>.</summary>
    public static string GetFill(int number) => IsHatched(number) ? $"url(#{GetHatchingId(number)})" : GetColor(number);

    public static string GetHatchingId(int number) => $"chart-hatching-{number}";
}
