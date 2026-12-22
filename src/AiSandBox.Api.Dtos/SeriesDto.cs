namespace AiSandBox.Api.Dtos;

/// <summary>A series with its settings and its progress, as it was saved last.</summary>
public sealed record SeriesDto
{
    public required long Id { get; init; }

    /// <summary>Queued, Running, Stopped, Interrupted, Completed or Failed.</summary>
    public required string State { get; init; }

    /// <summary>In total.</summary>
    public required int Episodes { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    public required int BlockSharePercent { get; init; }

    public required int MaxTurns { get; init; }

    public required int ActorSpeed { get; init; }

    public required string Brain { get; init; }

    public required long Seed { get; init; }

    /// <summary>The number in use, or the requested one before the start. Null when none was requested.</summary>
    public required int? Threads { get; init; }

    /// <summary>Won, lost and failed episodes.</summary>
    public required int Done { get; init; }

    public required int Left { get; init; }

    /// <summary>Episodes in which the exit was reached.</summary>
    public required int Won { get; init; }

    /// <summary>Episodes that ended at the turn limit.</summary>
    public required int Lost { get; init; }

    /// <summary>Episodes that ended with an error.</summary>
    public required int Failed { get; init; }

    /// <summary>Over all runs, without waiting.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>In the latest run. Null when no episode has ended in it.</summary>
    public required double? EpisodesPerSecond { get; init; }

    /// <summary>Only while the series runs and has a speed.</summary>
    public required long? SecondsLeft { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? FirstStarted { get; init; }

    /// <summary>Only of a completed or failed series.</summary>
    public required DateTimeOffset? Ended { get; init; }

    /// <summary>
    /// Only of a failed series: FailedEpisodesLimitReached, NoValidResult or WorkerFault.
    /// </summary>
    public required string? FailureReason { get; init; }

    /// <summary>The error code of the last failed episode.</summary>
    public required string? LastErrorCode { get; init; }
}
