namespace AiSandBox.Api.Dtos;

/// <summary>The limits, defaults and rules of <see cref="StartTrainingDto"/>.</summary>
public sealed record TrainingOptionsDto
{
    public required LimitsDto LargestMap { get; init; }

    /// <summary>The side of the first map and the difference to the next one. There is a stage for every multiple.</summary>
    public required int SideStep { get; init; }

    public required LimitsDto BlockSharePercent { get; init; }

    public required LimitsDto ActorSpeed { get; init; }

    public required LimitsDto VisionRadius { get; init; }

    public required DecimalLimitsDto ExitReward { get; init; }

    public required DecimalLimitsDto Penalty { get; init; }

    /// <summary>The most decimals of both rewards.</summary>
    public required int RewardDecimals { get; init; }

    public required LimitsDto ThresholdPercent { get; init; }

    /// <summary>Of a stage.</summary>
    public required LimitsDto Episodes { get; init; }

    /// <summary>Of a stage. The default is <see cref="DefaultTurnsPerSide"/> x the side.</summary>
    public required LimitsDto MaxTurns { get; init; }

    public required int DefaultTurnsPerSide { get; init; }

    /// <summary>The most steps of the longest episode of a stage: turns x speed.</summary>
    public required int MaxEpisodeSteps { get; init; }

    public required RolloutRulesDto Rollout { get; init; }

    public required int MaxNameLength { get; init; }
}
