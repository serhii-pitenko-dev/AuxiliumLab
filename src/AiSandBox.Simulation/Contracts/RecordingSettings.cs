namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// Which episodes of a series are recorded, and how many at most. An episode matches when it meets every condition that is
/// not null; both ends of a range are included. The limits are <see cref="RecordingLimits"/>.
/// </summary>
public sealed record RecordingSettings
{
    public EpisodeOutcome? Outcome { get; init; }

    /// <summary>Counts the steps of the hero, like all conditions about steps.</summary>
    public int? StepsFrom { get; init; }

    public int? StepsTo { get; init; }

    /// <summary>
    /// Steps / shortest path. This and <see cref="PathTo"/> match only episodes with
    /// <see cref="EpisodeOutcome.ExitReached"/>, so they cannot be combined with another outcome.
    /// </summary>
    public decimal? PathFrom { get; init; }

    public decimal? PathTo { get; init; }

    public int Maximum { get; init; } = 100;

    /// <summary>
    /// The recordings have the probabilities of the moves of trained models. They take more memory with it; which episodes are
    /// recorded does not depend on it.
    /// </summary>
    public bool WithProbabilities { get; init; }
}
