using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>
/// The figures of a series as the UI shows them. Host does not round: percentages and averages get 1 decimal, the path 2.
/// </summary>
internal static class FigureTexts
{
    private const string NoWonEpisodes = "no won episodes yet";
    private const string NoEndedEpisodes = "no won or lost episodes yet";

    /// <summary>Also of a series whose results are from before the shortest path was saved.</summary>
    private const string NoShortestPath = "no won episodes with a known shortest path yet";

    /// <summary>The rows of the comparison.</summary>
    public static readonly IReadOnlyList<(string Label, Func<SeriesFiguresDto, FigureText> Get)> Comparison =
    [
        ("Success rate", GetSuccessRate),
        ("Average steps", figures => GetAverage(figures.WonSteps)),
        ("Average turns", figures => GetAverage(figures.WonTurns)),
        ("Share of blocked steps", GetBlockedStepShare),
        ("Path compared with the shortest", GetPath),
        ("Won", figures => new FigureText(Format.Count(figures.Series.Won))),
        ("Lost", figures => new FigureText(Format.Count(figures.Series.Lost))),
        ("Failed", figures => new FigureText(Format.Count(figures.Series.Failed))),
    ];

    public static FigureText GetSuccessRate(SeriesFiguresDto figures) =>
        Get(figures.SuccessRate, Format.Percent, NoEndedEpisodes);

    public static FigureText GetBlockedStepShare(SeriesFiguresDto figures) =>
        Get(figures.BlockedStepShare, Format.Percent, NoEndedEpisodes);

    public static FigureText GetPath(SeriesFiguresDto figures) =>
        Get(figures.PathRatio, Format.TwoDecimals, figures.WonSteps is null ? NoWonEpisodes : NoShortestPath);

    public static FigureText GetAverage(ValueSpreadDto? spread) =>
        Get(spread?.Average, Format.OneDecimal, NoWonEpisodes);

    public static FigureText GetMedian(ValueSpreadDto? spread) =>
        Get(spread?.Median, Format.OneDecimal, NoWonEpisodes);

    public static FigureText GetMin(ValueSpreadDto? spread) => Get(spread?.Min, Format.Count, NoWonEpisodes);

    public static FigureText GetMax(ValueSpreadDto? spread) => Get(spread?.Max, Format.Count, NoWonEpisodes);

    private static FigureText Get<T>(T? value, Func<T, string> format, string reason)
        where T : struct =>
        value is { } figure ? new FigureText(format(figure)) : new FigureText(Format.None, reason);
}
