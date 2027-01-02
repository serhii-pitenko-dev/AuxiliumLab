using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries;

/// <summary>What the queries read of a training; the rest is calculated from it.</summary>
internal sealed record SavedTraining
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Null when it was started alone.</summary>
    public required TrainingExperiment? Experiment { get; init; }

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

    public required int? HeroLearnings { get; init; }

    public required int? EnemyLearnings { get; init; }

    /// <summary>See <see cref="Domain.Training.HeroModelStage"/>.</summary>
    public required int? HeroModelStage { get; init; }

    public required int? EnemyModelStage { get; init; }

    /// <summary>Of the training whose model the opponent plays with. Null when that is deleted, and without a model.</summary>
    public required string? OpponentName { get; init; }

    public required string? DeletedOpponentName { get; init; }

    /// <summary>How many points are saved.</summary>
    public required int Points { get; init; }

    /// <summary>Not a column: calculated from the whole queue.</summary>
    public QueuePlace? Queue { get; init; }

    /// <summary>Exact, over all stages.</summary>
    public TimeSpan RunningTime => new(Stages.Sum(stage => stage.RunningTime.Ticks));

    /// <param name="timeLeft">Is not saved.</param>
    public TrainingProgress ToProgress(TimeLeft? timeLeft) => new()
    {
        Id = Id,
        TimeLeft = timeLeft,
        Name = Name,
        Experiment = Experiment,
        State = State,
        Settings = Settings,
        Seed = Seed,
        Stages = [.. Stages.Select(stage => stage.ToProgress())],
        Trainer = Trainer,
        Created = Created,
        Started = Started,
        Ended = Ended,
        RunningSeconds = GetRunningSeconds(),
        SecondsPerEpisode = EpisodeTime.GetSeconds(RunningTime, Stages.Sum(stage => stage.Episodes)),
        Points = Points,
        ThresholdNotReached = ThresholdNotReached,
        Failure = Failure,
        Sides = [.. Settings.Learns.GetSides().Select(ToSide)],
        OpponentModel = (Settings.ModelId ?? Settings.Enemies.ModelId) is null
            ? null
            : UsedModels.Create(OpponentName, DeletedOpponentName),
        Queue = Queue,
    };

    public TrainingSummary ToSummary() => new()
    {
        Id = Id,
        Name = Name,
        Experiment = Experiment,
        State = State,
        Settings = Settings,
        CurrentStage = Stages.LastOrDefault(stage => stage.State != TrainingStageState.Waiting)?.ToProgress(),
        Created = Created,
        RunningSeconds = GetRunningSeconds(),
        Points = Points,
        Queue = Queue,
    };

    private LearningSideProgress ToSide(ActorSide side)
    {
        var (learnings, modelStage) = side == ActorSide.Hero
            ? (HeroLearnings, HeroModelStage)
            : (EnemyLearnings, EnemyModelStage);
        return new LearningSideProgress(
            side, learnings, State is TrainingState.Completed or TrainingState.Failed && modelStage is not null);
    }

    private long GetRunningSeconds() => RunningTime.Ticks / TimeSpan.TicksPerSecond;
}

internal sealed record SavedStage
{
    public required int Number { get; init; }

    public required TrainingStageSettings Settings { get; init; }

    public required int Games { get; init; }

    public required int? StepsPerGame { get; init; }

    public required TrainingStageState State { get; init; }

    public required long Episodes { get; init; }

    public required int LatestEpisodes { get; init; }

    public required int LatestWon { get; init; }

    public required long LatestWonSteps { get; init; }

    public required int LatestCaught { get; init; }

    public required long? LatestSteps { get; init; }

    public required CollisionSums? LatestCollisions { get; init; }

    public required long? GamesWithFewerEnemies { get; init; }

    public required TimeSpan RunningTime { get; init; }

    public TrainingStageProgress ToProgress() => new()
    {
        Number = Number,
        Settings = Settings,
        Games = Games,
        StepsPerGame = StepsPerGame,
        State = State,
        Episodes = Episodes,
        FoundExitRate = GetRate(LatestWon),
        CaughtRate = GetRate(LatestCaught),
        TurnLimitRate = GetRate(LatestEpisodes - LatestWon - LatestCaught),
        BlockedSteps = LatestSteps is { } steps ? Share(sums => sums.BlockedSteps, steps) : null,
        WalkedIntoEnemy = Share(sums => sums.WalkedIntoEnemy, LatestCaught),
        EnemiesInEachOthersWay = Share(sums => sums.EnemyStepsBlockedByEnemy, LatestCollisions?.EnemySteps ?? 0),
        GamesWithFewerEnemies = GamesWithFewerEnemies,
        AverageWonSteps = LatestWon == 0 ? null : (double)LatestWonSteps / LatestWon,
        RunningSeconds = RunningTime.Ticks / TimeSpan.TicksPerSecond,
        SecondsPerEpisode = EpisodeTime.GetSeconds(RunningTime, Episodes),
    };

    private CountedShare? Share(Func<CollisionSums, long> count, long of) =>
        LatestCollisions is { } sums ? new CountedShare(count(sums), of) : null;

    private double? GetRate(int episodes) => LatestEpisodes == 0 ? null : (double)episodes / LatestEpisodes;
}
