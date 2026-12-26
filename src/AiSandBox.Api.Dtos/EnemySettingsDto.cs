namespace AiSandBox.Api.Dtos;

/// <summary>
/// The settings of all enemies in a request. Host fills in the default of an omitted one. With 0 enemies the others have no
/// effect: they must be within their limits, and their defaults are saved. The limits and defaults are in
/// <see cref="EnemyOptionsDto"/>.
/// </summary>
public sealed record EnemySettingsDto
{
    /// <summary>
    /// How many. A map gets fewer when there is no room for them. Must be omitted when the map is not generated, also 0: then
    /// the enemies are those of the map.
    /// </summary>
    public int? Count { get; init; }

    /// <summary>
    /// The smallest distance to the hero at the start: the larger one of the differences in X and Y. Must be omitted when the map
    /// is not generated.
    /// </summary>
    public int? Distance { get; init; }

    /// <summary>The number of steps of an enemy in a turn.</summary>
    public int? Speed { get; init; }

    /// <summary>How far an enemy sees, in cells. -1: the whole map.</summary>
    public int? VisionRadius { get; init; }

    /// <summary>One of <see cref="EnemyOptionsDto.Brains"/>.</summary>
    public string? Brain { get; init; }

    /// <summary>
    /// The id of a <see cref="ModelDto"/> of the enemies. Given exactly with the brain TrainedModel. The vision radius is then the
    /// one of the model: omitted it is filled in, another one is refused.
    /// </summary>
    public long? ModelId { get; init; }
}
