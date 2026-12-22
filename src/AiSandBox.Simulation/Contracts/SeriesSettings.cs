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

    public BrainKind ActorBrain { get; init; } = EpisodeSetup.DefaultActorBrain;
}
