using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Counts the ended episodes of a stage and remembers the last <see cref="TrainingLimits.LatestEpisodes"/>. They are added in
/// the order of the messages to the trainer, in one message in the order of the games.
/// </summary>
internal sealed class StageOutcomes
{
    private readonly Queue<EpisodeResult> latest = new(TrainingLimits.LatestEpisodes + 1);

    public StageCounts Counts { get; private set; } =
        new() { LatestSteps = 0, LatestCollisions = CollisionSums.Zero };

    public void Add(EpisodeResult result)
    {
        latest.Enqueue(result);
        var (won, wonSteps, caught) = Count(result);
        long steps = result.Steps;
        var collisions = Counts.LatestCollisions! + CollisionSums.Of(result);
        if (latest.Count > TrainingLimits.LatestEpisodes)
        {
            var old = latest.Dequeue();
            var (oldWon, oldWonSteps, oldCaught) = Count(old);
            won -= oldWon;
            wonSteps -= oldWonSteps;
            caught -= oldCaught;
            steps -= old.Steps;
            collisions -= CollisionSums.Of(old);
        }

        Counts = new StageCounts(
            Counts.Episodes + 1,
            latest.Count,
            Counts.LatestWon + won,
            Counts.LatestWonSteps + wonSteps,
            Counts.LatestCaught + caught)
        {
            LatestSteps = Counts.LatestSteps + steps,
            LatestCollisions = collisions,
        };
    }

    private static (int Won, long WonSteps, int Caught) Count(EpisodeResult result) => result.Outcome switch
    {
        EpisodeOutcome.ExitReached => (1, result.Steps, 0),
        EpisodeOutcome.Caught => (0, 0, 1),
        _ => (0, 0, 0),
    };
}
