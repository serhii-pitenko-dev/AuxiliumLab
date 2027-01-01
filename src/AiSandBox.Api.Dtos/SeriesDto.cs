namespace AiSandBox.Api.Dtos;

/// <summary>A series with its settings and its progress, as it was saved last.</summary>
public sealed record SeriesDto
{
    public required long Id { get; init; }

    /// <summary>Queued, Running, Stopped, Interrupted, Completed or Failed.</summary>
    public required string State { get; init; }

    /// <summary>In total.</summary>
    public required int Episodes { get; init; }

    /// <summary>The size of the map, generated or not.</summary>
    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>Null when the maps are not generated.</summary>
    public required int? BlockSharePercent { get; init; }

    public required MapSourceDto MapSource { get; init; }

    /// <summary>Null when the series does not record.</summary>
    public required RecordingSettingsDto? Recording { get; init; }

    /// <summary>The number of recordings that the series has now.</summary>
    public required int Recordings { get; init; }

    public required int MaxTurns { get; init; }

    public required int ActorSpeed { get; init; }

    /// <summary>In cells. -1: the whole map.</summary>
    public required int VisionRadius { get; init; }

    public required string Brain { get; init; }

    /// <summary>Only with the brain TrainedModel.</summary>
    public required long? ModelId { get; init; }

    /// <summary>The current one, or the last one of a deleted model. Only with a model.</summary>
    public required string? ModelName { get; init; }

    /// <summary>Only an ended series can have a model that is deleted.</summary>
    public required bool ModelDeleted { get; init; }

    public required EnemiesDto Enemies { get; init; }

    public required long Seed { get; init; }

    /// <summary>The number in use, or the requested one before the start. Null when none was requested.</summary>
    public required int? Threads { get; init; }

    /// <summary>
    /// What was requested last, at the start or when the series was resumed. Null when it was left to the configuration of Host.
    /// </summary>
    public required int? RequestedThreads { get; init; }

    /// <summary>
    /// Those of the latest run. Null when the series has not run since it was queued: what an earlier run used is not kept.
    /// </summary>
    public required int? UsedThreads { get; init; }

    /// <summary>Won, lost and failed episodes.</summary>
    public required int Done { get; init; }

    public required int Left { get; init; }

    /// <summary>Episodes in which the exit was reached.</summary>
    public required int Won { get; init; }

    /// <summary>Episodes that ended in another way: at the turn limit or caught.</summary>
    public required int Lost { get; init; }

    /// <summary>Episodes that ended with an error.</summary>
    public required int Failed { get; init; }

    /// <summary>Over all runs, without waiting.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>The exact running time / <see cref="Done"/>, not rounded. Null when none has ended.</summary>
    public required double? SecondsPerEpisode { get; init; }

    /// <summary>In the latest run. Null when no episode has ended in it.</summary>
    public required double? EpisodesPerSecond { get; init; }

    /// <summary>Only while the series runs and has a speed.</summary>
    public required long? SecondsLeft { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? FirstStarted { get; init; }

    /// <summary>Only of a completed or failed series.</summary>
    public required DateTimeOffset? Ended { get; init; }

    /// <summary>
    /// Only of a failed series: FailedEpisodesLimitReached, NoValidResult, WorkerFault, ReadyMapUnreadable or ModelUnreadable.
    /// </summary>
    public required string? FailureReason { get; init; }

    /// <summary>The error code of the last failed episode.</summary>
    public required string? LastErrorCode { get; init; }

    /// <summary>Only while the series is queued.</summary>
    public required QueuePlaceDto? Queue { get; init; }
}
