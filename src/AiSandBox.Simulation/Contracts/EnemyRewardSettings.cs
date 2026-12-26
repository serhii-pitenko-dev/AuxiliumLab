namespace AiSandBox.Simulation.Contracts;

/// <summary>What an enemy that learns gets. Each at most 2 decimals.</summary>
public sealed record EnemyRewardSettings
{
    /// <summary>For every enemy when the hero is caught: 0.1 to 100.</summary>
    public decimal CatchReward { get; init; } = 1;

    /// <summary>In addition for the enemy in the cell of the hero: 0 to 100.</summary>
    public decimal CatchBonus { get; init; } = 0.2m;

    /// <summary>For every enemy when the hero reaches the exit: -100 to 0.</summary>
    public decimal ExitPenalty { get; init; } = -1;

    /// <summary>For the steps of a whole episode: -100 to 0.</summary>
    public decimal Penalty { get; init; } = -1;
}
