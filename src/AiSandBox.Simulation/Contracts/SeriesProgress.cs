namespace AiSandBox.Simulation.Contracts;

/// <summary>A series as it was saved last.</summary>
public sealed record SeriesProgress
{
    public required long Id { get; init; }

    public required SeriesState State { get; init; }

    /// <summary>Also has the number of episodes in total.</summary>
    public required SeriesSettings Settings { get; init; }

    /// <summary>Only with the brain <see cref="BrainKind.TrainedModel"/>.</summary>
    public required UsedModel? Model { get; init; }

    /// <summary>Of the enemies, as <see cref="Model"/> of the hero.</summary>
    public required UsedModel? EnemyModel { get; init; }

    /// <summary>Where the map of all episodes came from. Null when every episode generates its own.</summary>
    public required ReadyMapSource? ReadyMap { get; init; }

    /// <summary>Null when the series does not record.</summary>
    public required RecordingSettings? Recording { get; init; }

    /// <summary>The recordings that the series has now.</summary>
    public required int Recordings { get; init; }

    public required long Seed { get; init; }

    /// <summary>
    /// The requested number until the series starts to run, then the number really used. Null when none was requested and
    /// the series has not started since it was queued.
    /// </summary>
    public required int? Threads { get; init; }

    /// <summary>What was requested last, at the start or when the series was resumed. Null: the number of the configuration.</summary>
    public required int? RequestedThreads { get; init; }

    /// <summary>
    /// Those of the latest run. Null when the series has not run since it was queued: what an earlier run used is not kept.
    /// </summary>
    public required int? UsedThreads { get; init; }

    /// <summary>Episodes that ended with <see cref="EpisodeOutcome.ExitReached"/>.</summary>
    public required int Won { get; init; }

    /// <summary>Episodes that ended with any other outcome than <see cref="EpisodeOutcome.ExitReached"/>.</summary>
    public required int Lost { get; init; }

    /// <summary>Episodes ended by an exception. They have no result.</summary>
    public required int Failed { get; init; }

    /// <summary>Won, lost and failed.</summary>
    public required int Done { get; init; }

    public required int Left { get; init; }

    /// <summary>Whole seconds over all runs, without the time in which the series did not run.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>The exact running time / <see cref="Done"/>, not rounded. Null when none has ended.</summary>
    public required double? SecondsPerEpisode { get; init; }

    /// <summary>In the latest run. Null when no episode has ended in it.</summary>
    public required double? EpisodesPerSecond { get; init; }

    /// <summary>Rounded up. Null when the series is not running or has no speed yet.</summary>
    public required long? SecondsLeft { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? FirstStarted { get; init; }

    /// <summary>Only when the series is completed or failed.</summary>
    public required DateTimeOffset? Ended { get; init; }

    /// <summary>Only when the series is failed.</summary>
    public required SeriesFailureReason? FailureReason { get; init; }

    /// <summary>The error code of the last failed episode. Null when none has failed.</summary>
    public required string? LastErrorCode { get; init; }

    /// <summary>Only while the series is queued.</summary>
    public required QueuePlace? Queue { get; init; }
}
