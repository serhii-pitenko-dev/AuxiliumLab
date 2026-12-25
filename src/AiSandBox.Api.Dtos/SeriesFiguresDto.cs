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
    public required double? BlockedStepShare { get; init; }

    /// <summary>The average of steps / shortest path over the won episodes; 1 is perfect.</summary>
    public required double? PathRatio { get; init; }
}
