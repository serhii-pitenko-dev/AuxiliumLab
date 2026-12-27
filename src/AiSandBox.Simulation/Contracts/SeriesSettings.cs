using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>What all episodes of a series have in common.</summary>
public sealed record SeriesSettings
{
    /// <summary>1 to 1,000,000.</summary>
    public required int Episodes { get; init; }

    /// <summary>Every episode generates its own map from them. Null when all episodes get the same ready map.</summary>
    public MapSettings? Map { get; init; } = new();

    /// <summary>1 to 10,000.</summary>
    public int MaxTurns { get; init; } = EpisodeSetup.DefaultMaxTurns;

    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int ActorSpeed { get; init; } = EpisodeSetup.DefaultActorSpeed;

    /// <summary>In cells, 0 to 100, or <see cref="EpisodeLimits.WholeMapVision"/>.</summary>
    public int VisionRadius { get; init; } = EpisodeSetup.DefaultVisionRadius;

    public BrainKind ActorBrain { get; init; } = EpisodeSetup.DefaultActorBrain;

    /// <summary>The id of the training whose model plays. Null with every other brain.</summary>
    public long? ModelId { get; init; }

    /// <summary>
    /// How the number of the enemies is set; the one of <see cref="Map"/> follows from it. Omitted in a start, the number of the
    /// map is a fixed one. Null with a ready map.
    /// </summary>
    public EnemyAmount? EnemyAmount { get; init; }

    /// <summary>Of all enemies. Their number belongs to the map.</summary>
    public EnemySettings Enemies { get; init; } = new();
}
