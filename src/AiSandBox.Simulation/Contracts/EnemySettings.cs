namespace AiSandBox.Simulation.Contracts;

/// <summary>What all enemies have in common. Without enemies it has no effect.</summary>
public sealed record EnemySettings
{
    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int Speed { get; init; } = 2;

    /// <summary>In cells, 0 to 100, or <see cref="EpisodeLimits.WholeMapVision"/>.</summary>
    public int VisionRadius { get; init; } = 5;

    /// <summary>One of <see cref="SideBrains"/> of the enemies.</summary>
    public BrainKind Brain { get; init; } = BrainKind.Chaser;

    /// <summary>
    /// The id of the training whose model of the enemies plays. Null with every other brain. The engine does not read it: it gets
    /// the loaded model in <see cref="EpisodeSetup.EnemyModel"/>.
    /// </summary>
    public long? ModelId { get; init; }
}
