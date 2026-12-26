namespace AiSandBox.Api.Dtos;

/// <summary>
/// A new series. Only the number of episodes is required; Host fills in the default of everything else. The maps have one
/// source: generated (the default), <see cref="StartFrom"/> or <see cref="Map"/>. With one of the last two, width, height,
/// block share and the number and distance of the enemies must be omitted.
/// </summary>
public sealed record StartSeriesDto : IEpisodeSettingsDto
{
    public int? Episodes { get; init; }

    public int? Width { get; init; }

    public int? Height { get; init; }

    public int? BlockSharePercent { get; init; }

    public int? MaxTurns { get; init; }

    /// <summary>The number of steps in a turn.</summary>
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

    /// <summary>Episodes at the same time. Omitted: the number from Host's settings when the series starts to run.</summary>
    public int? Threads { get; init; }

    /// <summary>Omitted: nothing is recorded. An empty one records every episode up to the default maximum.</summary>
    public RecordingSettingsDto? Recording { get; init; }

    /// <summary>Every episode gets the map as it was after this step.</summary>
    public StartFromDto? StartFrom { get; init; }

    /// <summary>Every episode gets this map.</summary>
    public MapDto? Map { get; init; }
}
