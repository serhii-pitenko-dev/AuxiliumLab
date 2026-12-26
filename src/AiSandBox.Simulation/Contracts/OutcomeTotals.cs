namespace AiSandBox.Simulation.Contracts;

/// <summary>The saved results of a series with one outcome. There is at least one.</summary>
public sealed record OutcomeTotals
{
    public required EpisodeOutcome Outcome { get; init; }

    public required int Episodes { get; init; }

    /// <summary>All steps in these totals are those of the hero.</summary>
    public required long Steps { get; init; }

    /// <summary>The mean of the two middle values when their number is even.</summary>
    public required double MedianSteps { get; init; }

    public required int MinSteps { get; init; }

    public required int MaxSteps { get; init; }

    public required long Turns { get; init; }

    /// <inheritdoc cref="MedianSteps"/>
    public required double MedianTurns { get; init; }

    public required int MinTurns { get; init; }

    public required int MaxTurns { get; init; }

    public required long BlockedSteps { get; init; }

    /// <summary>The results that have a shortest path; those saved before feature 0008 have none.</summary>
    public required int EpisodesWithShortestPath { get; init; }

    /// <summary>The sum of steps / shortest path over <see cref="EpisodesWithShortestPath"/>, 0 when there are none.</summary>
    public required double PathRatios { get; init; }
}
