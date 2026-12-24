namespace AiSandBox.Api.Dtos;

/// <summary>A training with its settings and its progress, as it was saved last.</summary>
public sealed record TrainingDto
{
    /// <summary>Also the id of its model.</summary>
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Queued, Running, Completed or Failed.</summary>
    public required string State { get; init; }

    public required int LargestMap { get; init; }

    public required int BlockSharePercent { get; init; }

    public required int ActorSpeed { get; init; }

    public required int VisionRadius { get; init; }

    public required decimal ExitReward { get; init; }

    public required decimal Penalty { get; init; }

    public required int ThresholdPercent { get; init; }

    public required long Seed { get; init; }

    /// <summary>In their order.</summary>
    public required IReadOnlyList<TrainingStageDto> Stages { get; init; }

    /// <summary>What the trainer learns with, by its names. Null before the first stage.</summary>
    public required IReadOnlyDictionary<string, string>? LearningParameters { get; init; }

    /// <summary>Of the libraries of the trainer. Null before the first stage.</summary>
    public required IReadOnlyDictionary<string, string>? Versions { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? Started { get; init; }

    /// <summary>Only of a completed or failed training.</summary>
    public required DateTimeOffset? Ended { get; init; }

    /// <summary>Over all stages.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>It is completed, because two stages one after another have not reached the threshold.</summary>
    public required bool ThresholdNotReached { get; init; }

    /// <summary>Only of a failed training.</summary>
    public required TrainingFailureDto? Failure { get; init; }

    /// <summary>The model can be chosen as a brain.</summary>
    public required bool HasUsableModel { get; init; }

    /// <summary>Only while the training is queued.</summary>
    public required QueuePlaceDto? Queue { get; init; }
}
