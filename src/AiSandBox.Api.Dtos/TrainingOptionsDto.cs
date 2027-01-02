namespace AiSandBox.Api.Dtos;

/// <summary>The limits, defaults and rules of <see cref="StartTrainingDto"/>.</summary>
public sealed record TrainingOptionsDto
{
    /// <summary>Those that a training can be started with, the default one first.</summary>
    public required IReadOnlyList<TrainingModeDto> Modes { get; init; }

    /// <summary>The default is that of the mode that has this setting, see <see cref="Modes"/>.</summary>
    public required LimitsDto LearningsPerPhase { get; init; }

    /// <summary>Of the map of a stage, as the height. There is no default.</summary>
    public required LimitsDto Width { get; init; }

    public required LimitsDto Height { get; init; }

    /// <summary>
    /// Of the map that stages are proposed for, as the height: its smallest size is larger than that of a stage. The defaults are
    /// the size that they are proposed for first.
    /// </summary>
    public required LimitsDto ProposalWidth { get; init; }

    public required LimitsDto ProposalHeight { get; init; }

    /// <summary>How many a training can have.</summary>
    public required LimitsDto Stages { get; init; }

    public required LimitsDto BlockSharePercent { get; init; }

    public required LimitsDto ActorSpeed { get; init; }

    /// <summary>Of a side that learns. The default is that of the hero.</summary>
    public required LimitsDto VisionRadius { get; init; }

    /// <summary>The limits are also those of the reward of the enemies for a catch.</summary>
    public required DecimalLimitsDto ExitReward { get; init; }

    /// <summary>The limits are also those of all other penalties, except for the one below.</summary>
    public required DecimalLimitsDto Penalty { get; init; }

    /// <summary>For one hit into a wall, of both sides.</summary>
    public required DecimalLimitsDto WallPenalty { get; init; }

    /// <summary>See <see cref="EnemyRewardsDto"/>.</summary>
    public required DecimalLimitsDto CatchBonus { get; init; }

    /// <summary>The most decimals of all rewards and penalties, except for the one below.</summary>
    public required int RewardDecimals { get; init; }

    public required int WallPenaltyDecimals { get; init; }

    /// <summary>The default is that of the hero without enemies, see <see cref="Modes"/>.</summary>
    public required LimitsDto ThresholdPercent { get; init; }

    /// <summary>
    /// What marks a stage without enemies in a training with them, whatever the threshold of the training is. Not a setting.
    /// </summary>
    public required int ThresholdPercentWithoutEnemies { get; init; }

    /// <summary>The success of a stage is that of its latest episodes, at most this many. Not a setting.</summary>
    public required int LatestEpisodes { get; init; }

    /// <summary>Of a stage. The default is that of the hero.</summary>
    public required LimitsDto Episodes { get; init; }

    /// <summary>Of a stage. There is no default for all: Host proposes them for its size and the speed.</summary>
    public required LimitsDto MaxTurns { get; init; }

    /// <summary>
    /// The most steps of a side that learns in the longest episode of a stage: turns x speed. Those of all actors are limited by
    /// <see cref="OptionsDto.MaxEpisodeSteps"/>.
    /// </summary>
    public required int MaxEpisodeSteps { get; init; }

    public required RolloutRulesDto Rollout { get; init; }

    public required int MaxNameLength { get; init; }

    /// <summary>How many trainings an experiment can have at its start. There is no default.</summary>
    public required LimitsDto Variants { get; init; }

    /// <summary>Shorter than that of a training, which has the number of the variant too.</summary>
    public required int MaxExperimentNameLength { get; init; }
}
