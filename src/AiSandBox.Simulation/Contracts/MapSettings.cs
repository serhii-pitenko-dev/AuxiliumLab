namespace AiSandBox.Simulation.Contracts;

/// <summary>Settings of a generated map.</summary>
public sealed record MapSettings
{
    /// <summary>2 to 100.</summary>
    public int Width { get; init; } = 10;

    /// <summary>1 to 100.</summary>
    public int Height { get; init; } = 10;

    /// <summary>
    /// Whole percent, 0 to 50, of the cells without the actor's and the exit's. A small or narrow grid can get fewer
    /// blocks, because a path to the exit always stays free.
    /// </summary>
    public int BlockSharePercent { get; init; } = 20;
}
