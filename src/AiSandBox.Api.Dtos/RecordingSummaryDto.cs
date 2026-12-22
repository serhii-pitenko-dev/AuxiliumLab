namespace AiSandBox.Api.Dtos;

/// <summary>The result of a recorded episode.</summary>
public sealed record RecordingSummaryDto
{
    /// <summary>The number of the episode.</summary>
    public required int Episode { get; init; }

    /// <summary>ExitReached or TurnLimitReached.</summary>
    public required string Outcome { get; init; }

    public required int Turns { get; init; }

    public required int Steps { get; init; }

    public required int BlockedSteps { get; init; }

    /// <summary>The smallest number of steps from the actor to the exit on the initial map.</summary>
    public required int? ShortestPath { get; init; }

    /// <summary>Of the episode, not of the series.</summary>
    public required long Seed { get; init; }

    public required DateTimeOffset Saved { get; init; }
}
