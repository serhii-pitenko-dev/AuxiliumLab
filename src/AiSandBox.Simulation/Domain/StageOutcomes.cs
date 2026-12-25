using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Counts the ended episodes of a stage and remembers the last <see cref="TrainingLimits.LatestEpisodes"/>. They are added in
/// the order of the steps, in one step in the order of the games.
/// </summary>
internal sealed class StageOutcomes
{
    private readonly Queue<EpisodeResult> latest = new(TrainingLimits.LatestEpisodes + 1);

    public StageCounts Counts { get; private set; }

    public void Add(EpisodeResult result)
    {
        latest.Enqueue(result);
        var (won, wonSteps) = Count(result);
        if (latest.Count > TrainingLimits.LatestEpisodes)
        {
            var (oldWon, oldWonSteps) = Count(latest.Dequeue());
            won -= oldWon;
            wonSteps -= oldWonSteps;
        }

        Counts = new StageCounts(
            Counts.Episodes + 1, latest.Count, Counts.LatestWon + won, Counts.LatestWonSteps + wonSteps);
    }

    private static (int Won, long WonSteps) Count(EpisodeResult result) =>
        result.Outcome == EpisodeOutcome.ExitReached ? (1, result.Steps) : (0, 0);
}
