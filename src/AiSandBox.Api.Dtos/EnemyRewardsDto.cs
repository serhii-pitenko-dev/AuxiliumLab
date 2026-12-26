namespace AiSandBox.Api.Dtos;

/// <summary>
/// The rewards of every enemy that learns, each with at most 2 decimals. In a request an omitted one gets its default; in an
/// answer all are given.
/// </summary>
public sealed record EnemyRewardsDto
{
    /// <summary>For every enemy when the hero is caught. Above 0.</summary>
    public decimal? CatchReward { get; init; }

    /// <summary>In addition for the enemy in the cell of the hero. Not below 0.</summary>
    public decimal? CatchBonus { get; init; }

    /// <summary>For every enemy when the hero reaches the exit. Not above 0.</summary>
    public decimal? ExitPenalty { get; init; }

    /// <summary>For the steps of a whole episode. Not above 0.</summary>
    public decimal? Penalty { get; init; }
}
