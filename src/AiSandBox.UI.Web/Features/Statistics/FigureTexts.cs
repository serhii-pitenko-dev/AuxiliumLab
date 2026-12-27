using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>
/// The figures of a series as the UI shows them. Host does not round: percentages and averages get 1 decimal, the path 2.
/// </summary>
internal static class FigureTexts
{
    private const string NoWonEpisodes = "no won episodes yet";
    public const string NoEndedEpisodes = "no won or lost episodes yet";

    /// <summary>Also of a series whose results are from before the shortest path was saved.</summary>
    private const string NoShortestPath = "no won episodes with a known shortest path yet";

    /// <summary>The rows of the comparison.</summary>
    public static readonly IReadOnlyList<(string Label, Func<SeriesFiguresDto, FigureText> Get)> Comparison =
    [
        ("Success rate", GetSuccessRate),
        ("Average steps", figures => GetAverage(figures.WonSteps)),
        ("Average turns", figures => GetAverage(figures.WonTurns)),
        (CollisionTexts.BlockedSteps, GetBlockedSteps),
        (CollisionTexts.WalkedIntoEnemy, GetWalkedIntoEnemy),
        (CollisionTexts.EnemiesInEachOthersWay, GetEnemiesInEachOthersWay),
        ("Path compared with the shortest", GetPath),
        ("Won", figures => new FigureText(Format.Count(figures.Series.Won))),
        ("Lost", figures => new FigureText(Format.Count(figures.Series.Lost))),
        ("Failed", figures => new FigureText(Format.Count(figures.Series.Failed))),
    ];

    public static FigureText GetSuccessRate(SeriesFiguresDto figures) =>
        Get(figures.SuccessRate, Format.Percent, NoEndedEpisodes);

    public static FigureText GetBlockedSteps(SeriesFiguresDto figures) =>
        CollisionTexts.GetBlockedSteps(figures.BlockedSteps, NoEndedEpisodes);

    public static FigureText GetWalkedIntoEnemy(SeriesFiguresDto figures) => GetReasonWithoutCollisions(figures) is { } reason
        ? new FigureText(Format.None, reason)
        : CollisionTexts.GetWalkedIntoEnemy(
            figures.WalkedIntoEnemy, CollisionTexts.NoCaughtEpisode + GetCountedPart(figures), GetCountedPart(figures));

    public static FigureText GetEnemiesInEachOthersWay(SeriesFiguresDto figures) =>
        GetReasonWithoutCollisions(figures) is { } reason
            ? new FigureText(Format.None, reason)
            : CollisionTexts.GetEnemiesInEachOthersWay(
                figures.EnemiesInEachOthersWay, CollisionTexts.NoEnemySteps + GetCountedPart(figures), GetCountedPart(figures));

    /// <summary>
    /// From how many episodes the figures of the enemies are, when some were played before these were counted. Otherwise null.
    /// </summary>
    public static string? GetCollisionRemark(SeriesFiguresDto figures) =>
        figures.Series.Enemies.Count > 0 && GetCountedPart(figures) is { Length: > 0 }
            ? $"{CollisionTexts.WalkedIntoEnemy} and {CollisionTexts.EnemiesInEachOthersWay} are from "
                + $"{GetCountedEpisodes(figures)} episodes: the others were played before this was counted."
            : null;

    public static FigureText GetPath(SeriesFiguresDto figures) =>
        Get(figures.PathRatio, Format.TwoDecimals, figures.WonSteps is null ? NoWonEpisodes : NoShortestPath);

    public static FigureText GetAverage(ValueSpreadDto? spread) =>
        Get(spread?.Average, Format.OneDecimal, NoWonEpisodes);

    public static FigureText GetMedian(ValueSpreadDto? spread) =>
        Get(spread?.Median, Format.OneDecimal, NoWonEpisodes);

    public static FigureText GetMin(ValueSpreadDto? spread) => Get(spread?.Min, Format.Count, NoWonEpisodes);

    public static FigureText GetMax(ValueSpreadDto? spread) => Get(spread?.Max, Format.Count, NoWonEpisodes);

    /// <summary>Null when the series has episodes with enemies.</summary>
    private static string? GetReasonWithoutCollisions(SeriesFiguresDto figures) =>
        figures.Series.Enemies.Count is null or 0 ? CollisionTexts.NoEnemies
        : GetEnded(figures) == 0 ? NoEndedEpisodes
        : null;

    /// <summary>Empty when all episodes, or none, have the numbers of the collisions.</summary>
    private static string GetCountedPart(SeriesFiguresDto figures) =>
        figures.EpisodesWithCollisions > 0 && figures.EpisodesWithCollisions < GetEnded(figures)
            ? $", from {GetCountedEpisodes(figures)} episodes"
            : "";

    private static string GetCountedEpisodes(SeriesFiguresDto figures) =>
        $"{Format.Count(figures.EpisodesWithCollisions)} of {Format.Count(GetEnded(figures))}";

    private static int GetEnded(SeriesFiguresDto figures) => figures.Series.Won + figures.Series.Lost;

    private static FigureText Get<T>(T? value, Func<T, string> format, string reason)
        where T : struct =>
        value is { } figure ? new FigureText(format(figure)) : new FigureText(Format.None, reason);
}
