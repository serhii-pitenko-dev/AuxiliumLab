using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Contracts;

namespace AiSandBox.Statistics.Application.Queries;

/// <summary>The meaning of the totals of a series. Sums have 64 bits, divisions keep their fraction.</summary>
internal static class FiguresCalculator
{
    private const EpisodeOutcome Won = EpisodeOutcome.ExitReached;

    private static readonly EpisodeOutcome[] WaysToLose =
        [.. Enum.GetValues<EpisodeOutcome>().Where(way => way != Won)];

    public static SeriesFigures Calculate(SeriesResults results)
    {
        var won = Find(results, Won);
        var withCollisions = results.Outcomes.Sum(totals => totals.EpisodesWithCollisions);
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
            BlockedSteps = new CountedShare(
                results.Outcomes.Sum(totals => totals.BlockedSteps), results.Outcomes.Sum(totals => totals.Steps)),
            EpisodesWithCollisions = withCollisions,
            WalkedIntoEnemy = withCollisions == 0
                ? null
                : new CountedShare(
                    results.Outcomes.Sum(totals => totals.WalkedIntoEnemy),
                    Find(results, EpisodeOutcome.Caught)?.EpisodesWithCollisions ?? 0),
            EnemiesInEachOthersWay = withCollisions == 0
                ? null
                : new CountedShare(
                    results.Outcomes.Sum(totals => totals.EnemyStepsBlockedByEnemy),
                    results.Outcomes.Sum(totals => totals.EnemySteps)),
            PathRatio = won is null ? null : Divide(won.PathRatios, won.EpisodesWithShortestPath),
        };
    }

    private static OutcomeTotals? Find(SeriesResults results, EpisodeOutcome outcome) =>
        results.Outcomes.SingleOrDefault(totals => totals.Outcome == outcome);

    /// <summary>Null when there is nothing to divide by.</summary>
    private static double? Divide(double sum, long count) => count == 0 ? null : sum / count;
}
