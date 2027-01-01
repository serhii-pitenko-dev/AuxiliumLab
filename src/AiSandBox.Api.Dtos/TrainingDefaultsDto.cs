namespace AiSandBox.Api.Dtos;

/// <summary>
/// The defaults of the settings that not every training has. Null: the setting has no meaning in this training and must be
/// omitted.
/// </summary>
public sealed record TrainingDefaultsDto
{
    public required int? LearningsPerPhase { get; init; }

    /// <summary>Of the hero as the opponent.</summary>
    public required string? Brain { get; init; }

    /// <summary>Of the enemies as the opponent.</summary>
    public required string? EnemyBrain { get; init; }

    public required decimal? ExitReward { get; init; }

    public required decimal? CaughtPenalty { get; init; }

    public required decimal? Penalty { get; init; }

    public required decimal? WallPenalty { get; init; }

    public required EnemyRewardsDto? EnemyRewards { get; init; }

    public required int? ThresholdPercent { get; init; }

    /// <summary>
    /// The names of all settings that can have another value in every variant of an experiment of such trainings, in the order in
    /// which they are offered.
    /// </summary>
    public required IReadOnlyList<string> VaryingSettings { get; init; }
}
