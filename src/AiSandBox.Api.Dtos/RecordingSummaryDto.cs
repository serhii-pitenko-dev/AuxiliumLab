namespace AiSandBox.Api.Dtos;

/// <summary>The result of a recorded episode.</summary>
public sealed record RecordingSummaryDto
{
    /// <summary>The number of the episode.</summary>
    public required int Episode { get; init; }

    /// <summary>ExitReached, TurnLimitReached or Caught.</summary>
    public required string Outcome { get; init; }

    /// <summary>The number of the enemy that has caught the hero: 1 is the enemy with the lowest id. Only with Caught.</summary>
    public required int? CaughtBy { get; init; }

    public required int Turns { get; init; }

    /// <summary>Of the hero, like the blocked ones.</summary>
    public required int Steps { get; init; }

    /// <summary>Of all actors: the number of the last step of the recording.</summary>
    public required int AllSteps { get; init; }

    public required int BlockedSteps { get; init; }

    /// <summary>The smallest number of steps from the actor to the exit on the initial map.</summary>
    public required int? ShortestPath { get; init; }

    /// <summary>Of the episode, not of the series.</summary>
    public required long Seed { get; init; }

    public required DateTimeOffset Saved { get; init; }
}
