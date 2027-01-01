using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries;

/// <summary>What the queries read of a series; the rest of <see cref="SeriesProgress"/> is calculated from it.</summary>
internal sealed record SavedSeries
{
    public required long Id { get; init; }

    public required SeriesState State { get; init; }

    public required SeriesSettings Settings { get; init; }

    /// <summary>Of the training of the model of the hero. Null when that is deleted, and without a model.</summary>
    public required string? ModelName { get; init; }

    /// <summary>The last name of a model that is deleted.</summary>
    public required string? DeletedModelName { get; init; }

    /// <summary>As <see cref="ModelName"/>, of the enemies.</summary>
    public required string? EnemyModelName { get; init; }

    public required string? DeletedEnemyModelName { get; init; }

    public required ReadyMapSource? ReadyMap { get; init; }

    public required RecordingSettings? Recording { get; init; }

    public required int Recordings { get; init; }

    public required long Seed { get; init; }

    public required int? RequestedThreads { get; init; }

    public required int? UsedThreads { get; init; }

    public required int Won { get; init; }

    public required int Lost { get; init; }

    public required int Failed { get; init; }

    public required TimeSpan RunningTime { get; init; }

    public required int LatestRunEpisodes { get; init; }

    public required TimeSpan LatestRunTime { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? FirstStarted { get; init; }

    public required DateTimeOffset? Ended { get; init; }

    public required SeriesFailureReason? FailureReason { get; init; }

    public required string? LastErrorCode { get; init; }

    /// <summary>Not a column: calculated from the whole queue.</summary>
    public QueuePlace? Queue { get; init; }

    public SeriesProgress ToProgress()
    {
        var done = Won + Lost + Failed;
        var left = Settings.Episodes - done;
        var hasSpeed = LatestRunEpisodes > 0 && LatestRunTime > TimeSpan.Zero;
        return new SeriesProgress
        {
            Id = Id,
            State = State,
            Settings = Settings,
            Model = Settings.ModelId is null ? null : UsedModels.Create(ModelName, DeletedModelName),
            EnemyModel = Settings.Enemies.ModelId is null
                ? null
                : UsedModels.Create(EnemyModelName, DeletedEnemyModelName),
            ReadyMap = ReadyMap,
            Recording = Recording,
            Recordings = Recordings,
            Seed = Seed,
            Threads = UsedThreads ?? RequestedThreads,
            RequestedThreads = RequestedThreads,
            UsedThreads = UsedThreads,
            Won = Won,
            Lost = Lost,
            Failed = Failed,
            Done = done,
            Left = left,
            RunningSeconds = RunningTime.Ticks / TimeSpan.TicksPerSecond,
            SecondsPerEpisode = EpisodeTime.GetSeconds(RunningTime, done),
            EpisodesPerSecond = hasSpeed ? LatestRunEpisodes / LatestRunTime.TotalSeconds : null,
            SecondsLeft = hasSpeed && State == SeriesState.Running ? GetSecondsLeft(left) : null,
            Created = Created,
            FirstStarted = FirstStarted,
            Ended = Ended,
            FailureReason = FailureReason,
            LastErrorCode = LastErrorCode,
            Queue = Queue,
        };
    }

    /// <summary>
    /// Left / speed, rounded up. In whole numbers and not through the speed, whose rounding error could add a second.
    /// 128 bits, because a million episodes times a long run do not fit into 64.
    /// </summary>
    private long GetSecondsLeft(int left)
    {
        var divisor = (Int128)LatestRunEpisodes * TimeSpan.TicksPerSecond;
        return (long)((((Int128)left * LatestRunTime.Ticks) + divisor - 1) / divisor);
    }
}
