namespace AiSandBox.Api.Dtos;

/// <summary>A new live run. Host fills in the default of everything that is omitted.</summary>
public sealed record StartLiveRunDto : IEpisodeSettingsDto
{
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

    /// <summary>Any 64-bit number. Omitted: a random one, which the answer returns.</summary>
    public long? Seed { get; init; }
}
