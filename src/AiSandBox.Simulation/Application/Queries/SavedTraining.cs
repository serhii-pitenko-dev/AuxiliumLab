using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries;

/// <summary>What the queries read of a training; the rest is calculated from it.</summary>
internal sealed record SavedTraining
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    public required TrainingState State { get; init; }

    public required TrainingSettings Settings { get; init; }

    public required long Seed { get; init; }

    /// <summary>In their order.</summary>
    public required IReadOnlyList<SavedStage> Stages { get; init; }

    public required TrainerStarted? Trainer { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? Started { get; init; }

    public required DateTimeOffset? Ended { get; init; }

    public required bool ThresholdNotReached { get; init; }

    public required TrainingFailure? Failure { get; init; }

    /// <summary>Not a column: calculated from the whole queue.</summary>
    public QueuePlace? Queue { get; init; }

    public TrainingProgress ToProgress() => new()
    {
        Id = Id,
        Name = Name,
        State = State,
        Settings = Settings,
        Seed = Seed,
        Stages = [.. Stages.Select(stage => stage.ToProgress())],
        Trainer = Trainer,
        Created = Created,
        Started = Started,
        Ended = Ended,
        RunningSeconds = GetRunningSeconds(),
        ThresholdNotReached = ThresholdNotReached,
        Failure = Failure,
        HasUsableModel = State is TrainingState.Completed or TrainingState.Failed
            && Stages.Any(stage => stage.State is TrainingStageState.Reached or TrainingStageState.NotReached),
        Queue = Queue,
    };

    public TrainingSummary ToSummary() => new()
    {
        Id = Id,
        Name = Name,
        State = State,
        CurrentStage = Stages.LastOrDefault(stage => stage.State != TrainingStageState.Waiting)?.ToProgress(),
        Created = Created,
        RunningSeconds = GetRunningSeconds(),
        Queue = Queue,
    };

    private long GetRunningSeconds() => Stages.Sum(stage => stage.RunningTime.Ticks) / TimeSpan.TicksPerSecond;
}

internal sealed record SavedStage
{
    public required int Number { get; init; }

    public required TrainingStageSettings Settings { get; init; }

    public required int Games { get; init; }

    public required int StepsPerGame { get; init; }

    public required TrainingStageState State { get; init; }

    public required long Episodes { get; init; }

    public required int LatestEpisodes { get; init; }

    public required int LatestWon { get; init; }

    public required long LatestWonSteps { get; init; }

    public required TimeSpan RunningTime { get; init; }

    public TrainingStageProgress ToProgress() => new()
    {
        Number = Number,
        Settings = Settings,
        Games = Games,
        StepsPerGame = StepsPerGame,
        State = State,
        Episodes = Episodes,
        FoundExitRate = LatestEpisodes == 0 ? null : (double)LatestWon / LatestEpisodes,
        AverageWonSteps = LatestWon == 0 ? null : (double)LatestWonSteps / LatestWon,
        RunningSeconds = RunningTime.Ticks / TimeSpan.TicksPerSecond,
    };
}
