using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The episode settings of a preset, always with a generated map. The limits are <see cref="EpisodeLimits"/>.
/// </summary>
public sealed record PresetSettings
{
    public MapSettings Map { get; init; } = new();

    /// <summary>1 to 10,000.</summary>
    public int MaxTurns { get; init; } = EpisodeSetup.DefaultMaxTurns;

    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int ActorSpeed { get; init; } = EpisodeSetup.DefaultActorSpeed;

    /// <summary>In cells, 0 to 100, or <see cref="EpisodeLimits.WholeMapVision"/>.</summary>
    public int VisionRadius { get; init; } = EpisodeSetup.DefaultVisionRadius;

    public BrainKind ActorBrain { get; init; } = EpisodeSetup.DefaultActorBrain;

    /// <summary>See <see cref="SeriesSettings.ModelId"/>.</summary>
    public long? ModelId { get; init; }

    /// <summary>
    /// How the number of the enemies is set; the one of <see cref="Map"/> follows from it. Null only in a request to save: the
    /// number of the map is a fixed one.
    /// </summary>
    public EnemyAmount? EnemyAmount { get; init; }

    /// <summary>Of all enemies. Their number belongs to the map.</summary>
    public EnemySettings Enemies { get; init; } = new();
}
