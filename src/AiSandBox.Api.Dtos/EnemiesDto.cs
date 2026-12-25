namespace AiSandBox.Api.Dtos;

/// <summary>The enemies of a live run, a series or a preset in an answer. Without enemies the other values are the defaults.</summary>
public sealed record EnemiesDto
{
    /// <summary>The set number, or the number on the map when it is not generated.</summary>
    public required int Count { get; init; }

    /// <summary>The smallest distance to the hero at the start. Null when the map is not generated.</summary>
    public required int? Distance { get; init; }

    /// <summary>The number of steps of an enemy in a turn.</summary>
    public required int Speed { get; init; }

    /// <summary>In cells. -1: the whole map.</summary>
    public required int VisionRadius { get; init; }

    public required string Brain { get; init; }
}
