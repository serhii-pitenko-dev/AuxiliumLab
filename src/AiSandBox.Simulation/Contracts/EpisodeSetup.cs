namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// What the caller gives to run an episode. The world comes from exactly one source: <see cref="Map"/> (generated from
/// the seed) or <see cref="InitialState"/> (a ready world).
/// </summary>
public sealed record EpisodeSetup
{
    public required long Seed { get; init; }

    public MapSettings? Map { get; init; }

    public WorldState? InitialState { get; init; }

    /// <summary>1 to 10,000.</summary>
    public int MaxTurns { get; init; } = 200;

    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int ActorSpeed { get; init; } = 3;

    public BrainKind ActorBrain { get; init; } = BrainKind.Random;
}
