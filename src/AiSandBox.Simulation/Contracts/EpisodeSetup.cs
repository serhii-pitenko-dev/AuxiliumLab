using System.Text.Json.Serialization;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// What the caller gives to run an episode. The world comes from exactly one source: <see cref="Map"/> (generated from
/// the seed) or <see cref="InitialState"/> (a ready world).
/// </summary>
public sealed record EpisodeSetup
{
    internal const int DefaultMaxTurns = 200;
    internal const int DefaultActorSpeed = 3;
    internal const int DefaultVisionRadius = 5;
    internal const BrainKind DefaultActorBrain = BrainKind.Random;

    public required long Seed { get; init; }

    public MapSettings? Map { get; init; }

    public WorldState? InitialState { get; init; }

    /// <summary>1 to 10,000.</summary>
    public int MaxTurns { get; init; } = DefaultMaxTurns;

    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int ActorSpeed { get; init; } = DefaultActorSpeed;

    /// <summary>In cells, 0 to 100, or <see cref="EpisodeLimits.WholeMapVision"/>.</summary>
    public int VisionRadius { get; init; } = DefaultVisionRadius;

    public BrainKind ActorBrain { get; init; } = DefaultActorBrain;

    /// <summary>
    /// Given exactly with the brain <see cref="BrainKind.TrainedModel"/>, and with its <see cref="VisionRadius"/>. The episode
    /// does not dispose it.
    /// </summary>
    [JsonIgnore]
    public ITrainedModel? Model { get; init; }
}
