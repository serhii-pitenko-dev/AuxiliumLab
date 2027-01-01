using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Counts the ended episodes of a stage and remembers the last <see cref="TrainingLimits.LatestEpisodes"/>. They are added in
/// the order of the messages to the trainer, in one message in the order of the games.
/// </summary>
/// <param name="enemyCount">The set number of the stage. 0: without enemies.</param>
internal sealed class StageOutcomes(int enemyCount)
{
    private readonly Queue<EpisodeResult> latest = new(TrainingLimits.LatestEpisodes + 1);

    public StageCounts Counts { get; private set; } = new()
    {
        LatestSteps = 0,
        LatestCollisions = CollisionSums.Zero,
        GamesWithFewerEnemies = enemyCount > 0 ? 0 : null,
    };

    /// <param name="result">Of the ended episode.</param>
    /// <param name="placedEnemies">How many its first state had.</param>
    public void Add(EpisodeResult result, int placedEnemies)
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

            // Without enemies it stays null.
            GamesWithFewerEnemies = Counts.GamesWithFewerEnemies + (placedEnemies < enemyCount ? 1 : 0),
        };
    }

    private static (int Won, long WonSteps, int Caught) Count(EpisodeResult result) => result.Outcome switch
    {
        EpisodeOutcome.ExitReached => (1, result.Steps, 0),
        EpisodeOutcome.Caught => (0, 0, 1),
        _ => (0, 0, 0),
    };
}
