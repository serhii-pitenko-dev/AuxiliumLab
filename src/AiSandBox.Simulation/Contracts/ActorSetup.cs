using System.Text.Json.Serialization;

namespace AiSandBox.Simulation.Contracts;

/// <summary>One actor of an episode with its own settings.</summary>
public sealed record ActorSetup(ActorId Id, ActorSide Side, BrainKind Brain)
{
    /// <summary>The number of steps in a turn.</summary>
    public int Speed { get; init; } = EpisodeSetup.DefaultActorSpeed;

    /// <summary>In cells, or <see cref="EpisodeLimits.WholeMapVision"/>.</summary>
    public int VisionRadius { get; init; } = EpisodeSetup.DefaultVisionRadius;

    /// <summary>Given exactly with the brain <see cref="BrainKind.TrainedModel"/>.</summary>
    [JsonIgnore]
    public ITrainedModel? Model { get; init; }
}
