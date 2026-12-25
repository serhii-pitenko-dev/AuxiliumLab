using System.Text.Json.Serialization;

namespace AiSandBox.Simulation.Contracts;

/// <summary>What the decision session knows before the first observation; never the map.</summary>
public sealed record DecisionSetup(long Seed, IReadOnlyList<ActorSetup> Actors)
{
    /// <summary>See <see cref="EpisodeSetup.VisionRadius"/>.</summary>
    public int VisionRadius { get; init; } = EpisodeSetup.DefaultVisionRadius;

    /// <summary>See <see cref="EpisodeSetup.ActorSpeed"/>.</summary>
    public int ActorSpeed { get; init; } = EpisodeSetup.DefaultActorSpeed;

    /// <summary>The model of the actors with the brain <see cref="BrainKind.TrainedModel"/>. Null when there are none.</summary>
    [JsonIgnore]
    public ITrainedModel? Model { get; init; }
}
