namespace AiSandBox.Api.Dtos;

/// <summary>
/// The enemies of a live run, a series, a preset or a training in an answer. Without enemies the other values are the defaults.
/// </summary>
public sealed record EnemiesDto
{
    /// <summary>
    /// How the number is set, one of <see cref="EnemyOptionsDto.Ways"/>. Null when the map is not generated.
    /// </summary>
    public required string? Way { get; init; }

    /// <summary>What was set. Null with the way FixedNumber, which has only the number, and without a way.</summary>
    public required decimal? Value { get; init; }

    /// <summary>
    /// The number that follows from the setting for the size of the map, or the number on the map when it is not generated. Null
    /// only in a training without a fixed number: there every stage has its own, see <see cref="TrainingStageDto.EnemyCount"/>.
    /// </summary>
    public required int? Count { get; init; }

    /// <summary>The smallest distance to the hero at the start. Null when the map is not generated.</summary>
    public required int? Distance { get; init; }

    /// <summary>The number of steps of an enemy in a turn.</summary>
    public required int Speed { get; init; }

    /// <summary>In cells. -1: the whole map.</summary>
    public required int VisionRadius { get; init; }

    /// <summary>Null only in a training: when the enemies learn, and without enemies.</summary>
    public required string? Brain { get; init; }

    /// <summary>The id of a <see cref="ModelDto"/> of the enemies. Only with the brain TrainedModel.</summary>
    public long? ModelId { get; init; }

    /// <summary>The current one, or the last one of a deleted model. Only with a model.</summary>
    public string? ModelName { get; init; }

    /// <summary>Nothing new can be played with the model.</summary>
    public bool ModelDeleted { get; init; }
}
