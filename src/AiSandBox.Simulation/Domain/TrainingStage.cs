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
    }

    /// <summary>For EF Core.</summary>
    private TrainingStage()
    {
    }

    public long TrainingId { get; private set; }

    public int Number { get; private set; }

    public TrainingStageSettings Settings { get; private set; } = null!;

    public int Games { get; private set; }

    public int StepsPerGame { get; private set; }

    public TrainingStageState State { get; private set; }

    /// <summary>See <see cref="StageCounts"/>.</summary>
    public long Episodes { get; private set; }

    public int LatestEpisodes { get; private set; }

    public int LatestWon { get; private set; }

    public long LatestWonSteps { get; private set; }

    public TimeSpan RunningTime { get; private set; }

    /// <summary>It has a result, and its model was saved with it.</summary>
    public bool IsFinished => State is TrainingStageState.Reached or TrainingStageState.NotReached;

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
        (Episodes, LatestEpisodes, LatestWon, LatestWonSteps) = counts;
        RunningTime += elapsed;
    }

    /// <summary>Compares the share of found exits, not rounded, with the threshold.</summary>
    public void Finish(int thresholdPercent)
    {
        Require(TrainingStageState.Running);
        if (Episodes < Settings.Episodes)
        {
            throw new InvalidOperationException(
                $"Stage {Number} of training {TrainingId} has {Episodes} of {Settings.Episodes} episodes.");
        }

        State = 100L * LatestWon >= (long)thresholdPercent * LatestEpisodes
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
