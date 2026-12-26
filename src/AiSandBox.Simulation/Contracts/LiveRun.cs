namespace AiSandBox.Simulation.Contracts;

/// <summary>The live run that Host keeps, as it is now. Its steps are read in pieces, see <see cref="IGetLiveRunSteps"/>.</summary>
public sealed record LiveRun
{
    /// <summary>Never used again, also not after a restart of Host.</summary>
    public required Guid Id { get; init; }

    public required LiveRunState State { get; init; }

    public required LiveRunSettings Settings { get; init; }

    /// <summary>Only with the brain <see cref="BrainKind.TrainedModel"/>.</summary>
    public required UsedModel? Model { get; init; }

    /// <summary>Of the enemies, as <see cref="Model"/> of the hero.</summary>
    public required UsedModel? EnemyModel { get; init; }

    /// <summary>The given one. The seed of the episode is derived from it as for episode 1 of a series.</summary>
    public required long Seed { get; init; }

    /// <summary>The number of steps of the hero applied until now, as in <see cref="EpisodeResult.Steps"/>.</summary>
    public required int Steps { get; init; }

    /// <summary>
    /// The number of steps of all actors applied until now: the number of the last one. No step is added after the live run has
    /// ended.
    /// </summary>
    public required int AllSteps { get; init; }

    /// <summary>The turn of the last applied step, 0 when there is none. Null while it is running.</summary>
    public required int? Turns { get; init; }

    /// <summary>Only when it is completed.</summary>
    public required EpisodeOutcome? Outcome { get; init; }

    /// <summary>The number of the enemy that has caught the hero, from 1. Only with <see cref="EpisodeOutcome.Caught"/>.</summary>
    public required int? CaughtBy { get; init; }

    /// <summary>Only when it is failed.</summary>
    public required LiveRunFailure? Failure { get; init; }
}
