namespace AiSandBox.Simulation.Contracts;

/// <summary>The limits of the settings of an episode, each value included.</summary>
public static class EpisodeLimits
{
    public const int MinWidth = 2;
    public const int MaxWidth = 150;
    public const int MinHeight = 1;
    public const int MaxHeight = 100;
    public const int MinBlockSharePercent = 0;
    public const int MaxBlockSharePercent = 50;
    public const int MinTurns = 1;
    public const int MaxTurns = 10_000;
    public const int MinActorSpeed = 1;
    public const int MaxActorSpeed = 10;
    public const int MinVisionRadius = WholeMapVision;
    public const int MaxVisionRadius = 100;

    /// <summary>
    /// The only negative vision radius: the actor sees every cell, also behind blocks. 0 is a radius: only its own cell.
    /// </summary>
    public const int WholeMapVision = -1;
}
