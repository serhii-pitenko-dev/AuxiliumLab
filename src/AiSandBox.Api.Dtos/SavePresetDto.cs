namespace AiSandBox.Api.Dtos;

/// <summary>A new preset. Only the name is required; Host fills in the default of everything else.</summary>
public sealed record SavePresetDto : IEpisodeSettingsDto
{
    /// <summary>1 to 50 characters without spaces at its ends. Unique, ignoring case.</summary>
    public string? Name { get; init; }

    public int? Width { get; init; }

    public int? Height { get; init; }

    public int? BlockSharePercent { get; init; }

    public int? MaxTurns { get; init; }

    public int? ActorSpeed { get; init; }

    /// <summary>In cells. -1: the whole map.</summary>
    public int? VisionRadius { get; init; }

    public string? Brain { get; init; }

    /// <inheritdoc/>
    public long? ModelId { get; init; }

    /// <inheritdoc/>
    public EnemySettingsDto? Enemies { get; init; }
}
