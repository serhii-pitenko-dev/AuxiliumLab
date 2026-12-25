using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Statistics.Application.Queries;

/// <summary>The meaning of the totals of a series. Sums have 64 bits, divisions keep their fraction.</summary>
internal static class FiguresCalculator
{
    private const EpisodeOutcome Won = EpisodeOutcome.ExitReached;

    // Without Caught: no series can have enemies yet.
    private static readonly EpisodeOutcome[] WaysToLose =
        [.. Enum.GetValues<EpisodeOutcome>().Where(way => way is not (Won or EpisodeOutcome.Caught))];

    public static SeriesFigures Calculate(SeriesResults results)
    {
        var won = Find(results, Won);
        return new SeriesFigures
        {
            Series = results.Progress,
            SuccessRate = Divide(won?.Episodes ?? 0, results.Outcomes.Sum(totals => (long)totals.Episodes)),
            Losses = [.. WaysToLose.Select(way => new LossCount(way, Find(results, way)?.Episodes ?? 0))],
            WonSteps = won is null
                ? null
                : new ValueSpread((double)won.Steps / won.Episodes, won.MedianSteps, won.MinSteps, won.MaxSteps),
            WonTurns = won is null
                ? null
                : new ValueSpread((double)won.Turns / won.Episodes, won.MedianTurns, won.MinTurns, won.MaxTurns),
            BlockedStepShare = Divide(
                results.Outcomes.Sum(totals => totals.BlockedSteps), results.Outcomes.Sum(totals => totals.Steps)),
            PathRatio = won is null ? null : Divide(won.PathRatios, won.EpisodesWithShortestPath),
        };
    }

    private static OutcomeTotals? Find(SeriesResults results, EpisodeOutcome outcome) =>
        results.Outcomes.SingleOrDefault(totals => totals.Outcome == outcome);

    /// <summary>Null when there is nothing to divide by.</summary>
    private static double? Divide(double sum, long count) => count == 0 ? null : sum / count;
}
