namespace AiSandBox.Simulation.Contracts;

/// <summary>The size and the enemies of the ready map of a series, and where it came from.</summary>
public sealed record ReadyMapSource
{
    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>The number of enemies on the map.</summary>
    public required int EnemyCount { get; init; }

    /// <summary>Kept also when the recording no longer exists. Null when the map was given as it is.</summary>
    public RecordingStep? From { get; init; }
}
