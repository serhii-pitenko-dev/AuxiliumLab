namespace AiSandBox.Api.Dtos;

/// <summary>A stage of a <see cref="StartTrainingDto"/>. Only the size of its map is required.</summary>
public sealed record StartTrainingStageDto
{
    /// <summary>2 to 150.</summary>
    public int? Width { get; init; }

    /// <summary>1 to 100.</summary>
    public int? Height { get; init; }

    public int? Episodes { get; init; }

    /// <summary>Omitted: those that are proposed for a stage of this size. Turns x speed is limited too.</summary>
    public int? MaxTurns { get; init; }

    /// <summary>
    /// Omitted: whether the training has enemies. False is possible only when the hero learns, and at least one stage of a training
    /// with enemies has them.
    /// </summary>
    public bool? WithEnemies { get; init; }

    /// <summary>
    /// The number of enemies in this stage, 1 to 50, as many as have room on its map. Omitted: it follows from the setting of the
    /// training. Must be omitted in a stage without enemies.
    /// </summary>
    public int? EnemyCount { get; init; }
}
