namespace AiSandBox.Api.Dtos;

/// <summary>For which map and which training stages are proposed. The first three are required.</summary>
public sealed record ProposedStagesQueryDto
{
    /// <summary>10 to 150.</summary>
    public int? Width { get; init; }

    /// <summary>10 to 100.</summary>
    public int? Height { get; init; }

    /// <summary>The number of steps of the hero in a turn. It limits the turns of a stage.</summary>
    public int? ActorSpeed { get; init; }

    /// <summary>As <see cref="StartTrainingDto.Learns"/>. Omitted: the hero.</summary>
    public string? Learns { get; init; }

    /// <summary>As <see cref="EnemySettingsDto.Way"/>.</summary>
    public string? EnemyWay { get; init; }

    /// <summary>As <see cref="EnemySettingsDto.Count"/>. Omitted without a way: no enemies.</summary>
    public int? EnemyCount { get; init; }

    /// <summary>As <see cref="EnemySettingsDto.Value"/>.</summary>
    public decimal? EnemyValue { get; init; }

    /// <summary>The number of steps of an enemy in a turn.</summary>
    public int? EnemySpeed { get; init; }

    /// <summary>Stages that are too narrow for it are left out. The map itself must be wider.</summary>
    public int? EnemyDistance { get; init; }

    /// <summary>
    /// In whole percent, as <see cref="StartTrainingDto.BlockSharePercent"/>. Only for the room for the enemies: stages without it
    /// are left out, and the map itself must have it.
    /// </summary>
    public int? BlockSharePercent { get; init; }
}
