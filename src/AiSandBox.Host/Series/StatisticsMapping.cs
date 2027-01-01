using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>From the contracts of Statistics to the DTOs of the API.</summary>
internal static class StatisticsMapping
{
    public static SeriesComparisonDto ToDto(this SeriesComparison comparison) =>
        new(comparison.SameConditions, [.. comparison.Series.Select(ToDto)], comparison.ReadyMapGroups);

    public static PagedListDto<SeriesFiguresDto> ToDto(this SeriesFiguresList list) =>
        new([.. list.Items.Select(ToDto)], list.Total);

    private static SeriesFiguresDto ToDto(SeriesFigures figures) => new()
    {
        Series = figures.Series.ToDto(),
        SuccessRate = figures.SuccessRate,
        Losses = [.. figures.Losses.Select(loss => new LossCountDto(loss.Outcome.ToString(), loss.Episodes))],
        WonSteps = figures.WonSteps.ToDto(),
        WonTurns = figures.WonTurns.ToDto(),
        BlockedSteps = figures.BlockedSteps.ToDto(),
        EpisodesWithCollisions = figures.EpisodesWithCollisions,
        WalkedIntoEnemy = figures.WalkedIntoEnemy?.ToDto(),
        EnemiesInEachOthersWay = figures.EnemiesInEachOthersWay?.ToDto(),
        PathRatio = figures.PathRatio,
    };

    public static CountedShareDto ToDto(this CountedShare share) => new(share.Count, share.Of);

    private static ValueSpreadDto? ToDto(this ValueSpread? spread) =>
        spread is null ? null : new ValueSpreadDto(spread.Average, spread.Median, spread.Min, spread.Max);
}
