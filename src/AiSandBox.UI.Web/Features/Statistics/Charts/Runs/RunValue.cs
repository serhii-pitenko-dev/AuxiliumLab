using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>What the vertical axis can show of a series. Shares are 0 to 1, of the episodes with a result.</summary>
public sealed class RunValue : IAxisChoice
{
    /// <summary>Of the hero.</summary>
    public static readonly RunValue Success = CreateShare("Success", figures => figures.Series.Won);

    public static readonly RunValue Caught = CreateShare("Caught", figures => GetLosses(figures, EpisodeOutcomes.Caught));

    public static readonly RunValue TurnLimit =
        CreateShare("Turn limit", figures => GetLosses(figures, EpisodeOutcomes.TurnLimitReached));

    public static readonly RunValue AverageSteps = new()
    {
        Name = "Average steps of won episodes",
        Get = figures => figures.WonSteps?.Average,
        GetReason = figures => FigureTexts.GetAverage(figures.WonSteps).Reason,
        Format = Shell.Format.OneDecimal,
        IsShare = false,
    };

    public static readonly RunValue Path = new()
    {
        Name = "Path compared with the shortest",
        Get = figures => figures.PathRatio,
        GetReason = figures => FigureTexts.GetPath(figures).Reason,
        Format = Shell.Format.TwoDecimals,
        IsShare = false,
    };

    public static readonly RunValue BlockedSteps =
        CreateCounted(CollisionTexts.BlockedSteps, figures => figures.BlockedSteps, FigureTexts.GetBlockedSteps);

    public static readonly RunValue WalkedIntoEnemy =
        CreateCounted(CollisionTexts.WalkedIntoEnemy, figures => figures.WalkedIntoEnemy, FigureTexts.GetWalkedIntoEnemy);

    public static readonly RunValue EnemiesInEachOthersWay = CreateCounted(
        CollisionTexts.EnemiesInEachOthersWay,
        figures => figures.EnemiesInEachOthersWay,
        FigureTexts.GetEnemiesInEachOthersWay);

    /// <summary>The default first.</summary>
    public static readonly IReadOnlyList<RunValue> All =
        [Success, Caught, TurnLimit, AverageSteps, Path, BlockedSteps, WalkedIntoEnemy, EnemiesInEachOthersWay];

    private RunValue()
    {
    }

    public required string Name { get; init; }

    /// <summary>Null when the series has no such value, which is not 0.</summary>
    public required Func<SeriesFiguresDto, double?> Get { get; init; }

    /// <summary>Why there is no value. Null when there is one.</summary>
    public required Func<SeriesFiguresDto, string?> GetReason { get; init; }

    /// <summary>The numbers behind the value, for the tooltip. Null when there are none to show.</summary>
    public Func<SeriesFiguresDto, string?> GetDetail { get; init; } = _ => null;

    public required Func<double, string> Format { get; init; }

    /// <summary>The axis is always 0 to 100%. Otherwise it goes from 0 to the highest value.</summary>
    public required bool IsShare { get; init; }

    public static int GetEnded(SeriesDto series) => series.Won + series.Lost;

    private static RunValue CreateShare(string name, Func<SeriesFiguresDto, int> getPart) => new()
    {
        Name = name,
        Get = figures => GetEnded(figures.Series) is var ended and > 0 ? (double)getPart(figures) / ended : null,
        GetReason = figures => GetEnded(figures.Series) > 0 ? null : FigureTexts.NoEndedEpisodes,
        Format = ChartTexts.Percent,
        IsShare = true,
    };

    private static RunValue CreateCounted(
        string name, Func<SeriesFiguresDto, CountedShareDto?> getShare, Func<SeriesFiguresDto, FigureText> getText) => new()
    {
        Name = name,
        Get = figures => getShare(figures)?.Value,
        GetReason = figures => getText(figures).Reason,
        GetDetail = figures => getText(figures).Detail,
        Format = ChartTexts.Percent,
        IsShare = true,
    };

    private static int GetLosses(SeriesFiguresDto figures, string outcome) =>
        figures.Losses.Where(loss => loss.Outcome == outcome).Sum(loss => loss.Episodes);
}
