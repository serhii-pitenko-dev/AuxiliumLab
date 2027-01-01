namespace AiSandBox.Simulation.Contracts;

/// <summary>Settings of a generated map.</summary>
public sealed record MapSettings
{
    /// <summary>2 to 150.</summary>
    public int Width { get; init; } = 10;

    /// <summary>1 to 100.</summary>
    public int Height { get; init; } = 10;

    /// <summary>
    /// Whole percent, 0 to 50, of the cells without the actor's and the exit's. A small or narrow grid can get fewer
    /// blocks, because a path to the exit always stays free.
    /// </summary>
    public int BlockSharePercent { get; init; } = 20;

    /// <summary>
    /// 0 to 50, in new work at most <see cref="SharedKernel.EnemyAmount.GetLimit"/>. A map whose blocks leave less room gets fewer.
    /// It is calculated when the settings that the map belongs to have an <see cref="SharedKernel.EnemyAmount"/>.
    /// </summary>
    public int EnemyCount { get; init; }

    /// <summary>
    /// 1 to 100: the smallest distance max(|dx|, |dy|) of an enemy to the hero at the start. Without enemies it has no effect.
    /// </summary>
    public int EnemyDistance { get; init; } = 5;
}
