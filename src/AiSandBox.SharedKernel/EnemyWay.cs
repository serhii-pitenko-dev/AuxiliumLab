namespace AiSandBox.SharedKernel;

/// <summary>How the number of enemies on a map is set. The numbers are saved in the database.</summary>
public enum EnemyWay
{
    /// <summary>The same number on every map.</summary>
    FixedNumber = 1,

    /// <summary>Percent of all cells of the map, also of those with blocks.</summary>
    PercentOfCells = 2,

    /// <summary>So many per 100 cells. Gives the same numbers as <see cref="PercentOfCells"/>.</summary>
    Per10x10ByArea = 3,

    /// <summary>So many on 10x10; the number grows with the side of the map and not with its area.</summary>
    Per10x10BySide = 4,
}
