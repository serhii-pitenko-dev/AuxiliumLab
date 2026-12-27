namespace AiSandBox.Api.Dtos;

/// <summary>The figures of one series, not rounded. A figure is null when there is no episode to calculate it from.</summary>
public sealed record SeriesFiguresDto
{
    /// <summary>Also has the numbers of won, lost and failed episodes, from the same moment as the figures.</summary>
    public required SeriesDto Series { get; init; }

    /// <summary>Won / (won + lost).</summary>
    public required double? SuccessRate { get; init; }

    /// <summary>One for every way to lose, also when no episode ended like this.</summary>
    public required IReadOnlyList<LossCountDto> Losses { get; init; }

    /// <summary>Steps of the hero in the won episodes, like all steps here.</summary>
    public required ValueSpreadDto? WonSteps { get; init; }

    /// <summary>Turns of the won episodes.</summary>
    public required ValueSpreadDto? WonTurns { get; init; }

    /// <summary>All blocked steps / all steps, over won and lost episodes.</summary>
    public required CountedShareDto BlockedSteps { get; init; }

    /// <summary>
    /// How many won and lost episodes have the numbers for the two figures below. The others were played before these were
    /// counted, and are in neither part of the shares.
    /// </summary>
    public required int EpisodesWithCollisions { get; init; }

    /// <summary>
    /// Episodes that the hero ended by entering the cell of an enemy that it saw before / all caught ones. Null when no episode
    /// has the number.
    /// </summary>
    public required CountedShareDto? WalkedIntoEnemy { get; init; }

    /// <summary>Steps of enemies that another enemy has blocked / all steps of enemies. Null as above.</summary>
    public required CountedShareDto? EnemiesInEachOthersWay { get; init; }

    /// <summary>The average of steps / shortest path over the won episodes; 1 is perfect.</summary>
    public required double? PathRatio { get; init; }
}
