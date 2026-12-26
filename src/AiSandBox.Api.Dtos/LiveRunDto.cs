namespace AiSandBox.Api.Dtos;

/// <summary>The live run that Host keeps, as it is now.</summary>
public sealed record LiveRunDto
{
    public required Guid Id { get; init; }

    /// <summary>Running, Completed, Failed or Stopped.</summary>
    public required string State { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }

    public required int BlockSharePercent { get; init; }

    public required int MaxTurns { get; init; }

    public required int ActorSpeed { get; init; }

    /// <summary>In cells. -1: the whole map.</summary>
    public required int VisionRadius { get; init; }

    public required string Brain { get; init; }

    /// <summary>Only with the brain TrainedModel.</summary>
    public required long? ModelId { get; init; }

    /// <summary>The one at the start of the live run. Only with a model.</summary>
    public required string? ModelName { get; init; }

    /// <summary>The live run cannot be saved any more, unless it was saved before.</summary>
    public required bool ModelDeleted { get; init; }

    public required EnemiesDto Enemies { get; init; }

    /// <summary>The given or the random one, as in <see cref="LiveRunStartedDto"/>.</summary>
    public required long Seed { get; init; }

    /// <summary>The steps of the hero that Host has played until now.</summary>
    public required int Steps { get; init; }

    /// <summary>
    /// The steps of all actors that Host has played until now: the number of the last one. No step is added after the live run
    /// has ended.
    /// </summary>
    public required int AllSteps { get; init; }

    /// <summary>The turn of the last step, 0 when there is none. Null while it is running.</summary>
    public required int? Turns { get; init; }

    /// <summary>Only of a completed one: ExitReached, TurnLimitReached or Caught.</summary>
    public required string? Outcome { get; init; }

    /// <summary>The number of the enemy that has caught the hero: 1 is the enemy with the lowest id. Only with Caught.</summary>
    public required int? CaughtBy { get; init; }

    /// <summary>Only of a failed one.</summary>
    public required LiveRunFailureDto? Failure { get; init; }
}
