namespace AiSandBox.Api.Dtos;

/// <summary>A new training. Host fills in the default of everything that is omitted.</summary>
public sealed record StartTrainingDto
{
    /// <summary>1 to 50 characters without spaces at its ends. Unique, ignoring case. Omitted: made from the settings.</summary>
    public string? Name { get; init; }

    /// <summary>
    /// Who learns, one of <see cref="TrainingOptionsDto.Modes"/>. Omitted: the hero. A setting that has no meaning in the mode must
    /// be omitted, also with its default; <see cref="TrainingDefaultsDto"/> says which.
    /// </summary>
    public string? Learns { get; init; }

    /// <summary>After how many learnings the sides change. Only when they learn in turns; the hero begins.</summary>
    public int? LearningsPerPhase { get; init; }

    /// <summary>Whole percent of the cells without the actor's and the exit's.</summary>
    public int? BlockSharePercent { get; init; }

    /// <summary>The number of steps of the hero in a turn.</summary>
    public int? ActorSpeed { get; init; }

    /// <summary>
    /// Of the hero, in cells. 1 to 10 when it learns. Otherwise as in an episode, and with a model omitted or that of the model.
    /// </summary>
    public int? VisionRadius { get; init; }

    /// <summary>Of the hero, only when it does not learn.</summary>
    public string? Brain { get; init; }

    /// <summary>The id of a <see cref="ModelDto"/> of the hero. Given exactly with the brain TrainedModel.</summary>
    public long? ModelId { get; init; }

    /// <summary>
    /// Omitted: no enemies. The vision radius is 1 to 10 when they learn, and brain and model are given only when they do not.
    /// </summary>
    public EnemySettingsDto? Enemies { get; init; }

    /// <summary>At most 2 decimals. Only when the hero learns, as the three below.</summary>
    public decimal? ExitReward { get; init; }

    /// <summary>For the hero that is caught, at most 2 decimals. Not above 0. Only with enemies.</summary>
    public decimal? CaughtPenalty { get; init; }

    /// <summary>For a whole episode without the exit, at most 2 decimals. Not above 0.</summary>
    public decimal? Penalty { get; init; }

    /// <summary>
    /// For every single hit into a wall, a step into a block or over the edge of the map: -1 to 0, at most 4 decimals. Omitted: 0.
    /// </summary>
    public decimal? WallPenalty { get; init; }

    /// <summary>Only when the enemies learn.</summary>
    public EnemyRewardsDto? EnemyRewards { get; init; }

    /// <summary>
    /// The success that a stage must have, in whole percent: found exits when the hero learns, catches when the enemies learn. In a
    /// training with enemies it is only for the stages with them.
    /// </summary>
    public int? ThresholdPercent { get; init; }

    /// <summary>Any 64-bit number. Omitted: a random one, which the answer returns.</summary>
    public long? Seed { get; init; }

    /// <summary>
    /// 1 to 10, played in this order. Sizes can be repeated. Omitted: those that are proposed for a map of the default size
    /// and the other settings.
    /// </summary>
    public IReadOnlyList<StartTrainingStageDto?>? Stages { get; init; }
}
