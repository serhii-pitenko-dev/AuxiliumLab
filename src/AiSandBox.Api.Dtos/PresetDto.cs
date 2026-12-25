namespace AiSandBox.Api.Dtos;

/// <summary>
/// Saved episode settings that fill a form. They were within the limits when they were saved, which can have changed since.
/// </summary>
public sealed record PresetDto
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    public required int BlockSharePercent { get; init; }

    public required int MaxTurns { get; init; }

    public required int ActorSpeed { get; init; }

    /// <summary>In cells. -1: the whole map.</summary>
    public required int VisionRadius { get; init; }

    public required string Brain { get; init; }

    /// <summary>Only with the brain TrainedModel.</summary>
    public required long? ModelId { get; init; }

    /// <summary>The current one. Only with a model, which cannot be deleted as long as the preset is there.</summary>
    public required string? ModelName { get; init; }

    public required EnemiesDto Enemies { get; init; }
}
