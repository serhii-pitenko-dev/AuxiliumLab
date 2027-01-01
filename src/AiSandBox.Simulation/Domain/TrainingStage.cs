using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>A stage of a <see cref="Training"/>, which decides about every change.</summary>
internal sealed class TrainingStage
{
    /// <param name="number">From 1.</param>
    public TrainingStage(long trainingId, int number, TrainingStageSettings settings, RolloutSize rollout)
    {
        TrainingId = trainingId;
        Number = number;
        Settings = settings;
        Games = rollout.Games;
        StepsPerGame = rollout.StepsPerGame;
        State = TrainingStageState.Waiting;
        GamesWithFewerEnemies = settings.WithEnemies ? 0 : null;
    }

    /// <summary>For EF Core.</summary>
    private TrainingStage()
    {
    }

    public long TrainingId { get; private set; }

    public int Number { get; private set; }

    public TrainingStageSettings Settings { get; private set; } = null!;

    public int Games { get; private set; }

    /// <summary>See <see cref="RolloutSize"/>.</summary>
    public int? StepsPerGame { get; private set; }

    public TrainingStageState State { get; private set; }

    /// <summary>See <see cref="StageCounts"/>.</summary>
    public long Episodes { get; private set; }

    public int LatestEpisodes { get; private set; }

    public int LatestWon { get; private set; }

    public long LatestWonSteps { get; private set; }

    public int LatestCaught { get; private set; }

    /// <summary>Null, like the collisions, before the stage has played and when it did before feature 0021.</summary>
    public long? LatestSteps { get; private set; }

    public CollisionSums? LatestCollisions { get; private set; }

    /// <summary>
    /// See <see cref="StageCounts.GamesWithFewerEnemies"/>. Null also when the stage was created before feature 0023 and has not
    /// played since.
    /// </summary>
    public long? GamesWithFewerEnemies { get; private set; }

    public TimeSpan RunningTime { get; private set; }

    /// <summary>It has a result, and the models that have learned were saved with it.</summary>
    public bool IsFinished =>
        State is TrainingStageState.Reached or TrainingStageState.NotReached or TrainingStageState.Finished;

    public void Start()
    {
        Require(TrainingStageState.Waiting);
        State = TrainingStageState.Running;
    }

    /// <param name="counts">Of the whole stage.</param>
    /// <param name="elapsed">Since the last call.</param>
    public void SetProgress(StageCounts counts, TimeSpan elapsed)
    {
        Require(TrainingStageState.Running);
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        (Episodes, LatestEpisodes, LatestWon, LatestWonSteps, LatestCaught) = counts;
        (LatestSteps, LatestCollisions) = (counts.LatestSteps, counts.LatestCollisions);
        GamesWithFewerEnemies = counts.GamesWithFewerEnemies;
        RunningTime += elapsed;
    }

    /// <summary>Compares the share of the success, not rounded, with the threshold.</summary>
    /// <param name="side">The one that learns: exits for the hero, catches for the enemies.</param>
    /// <param name="thresholdPercent">Of this stage. Null when both sides learn: then nothing is compared.</param>
    public void Finish(ActorSide side, int? thresholdPercent)
    {
        Require(TrainingStageState.Running);
        if (Episodes < Settings.Episodes)
        {
            throw new InvalidOperationException(
                $"Stage {Number} of training {TrainingId} has {Episodes} of {Settings.Episodes} episodes.");
        }

        if (thresholdPercent is not { } threshold)
        {
            State = TrainingStageState.Finished;
            return;
        }

        var counts = new StageCounts(Episodes, LatestEpisodes, LatestWon, LatestWonSteps, LatestCaught);
        State = 100L * counts.GetLatestSuccess(side) >= (long)threshold * LatestEpisodes
            ? TrainingStageState.Reached
            : TrainingStageState.NotReached;
    }

    private void Require(TrainingStageState state)
    {
        if (State != state)
        {
            throw new InvalidOperationException(
                $"Stage {Number} of training {TrainingId} is {State}, but must be {state}.");
        }
    }
}
