using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Contracts;

/// <summary>
/// The figures of one series, not rounded. A figure is null when there is no episode to calculate it from. Failed episodes
/// have no result, so they are part of no figure.
/// </summary>
public sealed record SeriesFigures
{
    /// <summary>Its state, settings, seed, start and numbers of episodes, from the same moment as the figures.</summary>
    public required SeriesProgress Series { get; init; }

    /// <summary>Won / (won + lost).</summary>
    public required double? SuccessRate { get; init; }

    /// <summary>One for every way to lose, also when no episode ended like this.</summary>
    public required IReadOnlyList<LossCount> Losses { get; init; }

    /// <summary>Steps of the hero in the won episodes, like all steps here.</summary>
    public required ValueSpread? WonSteps { get; init; }

    /// <summary>Turns of the won episodes.</summary>
    public required ValueSpread? WonTurns { get; init; }

    /// <summary>All blocked steps / all steps, over won and lost episodes.</summary>
    public required double? BlockedStepShare { get; init; }

    /// <summary>
    /// The average of steps / shortest path over the won episodes that have a shortest path; 1 is perfect.
    /// </summary>
    public required double? PathRatio { get; init; }
}
