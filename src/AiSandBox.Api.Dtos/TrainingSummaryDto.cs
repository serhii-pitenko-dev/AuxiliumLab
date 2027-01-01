namespace AiSandBox.Api.Dtos;

/// <summary>One line in the list of trainings.</summary>
public sealed record TrainingSummaryDto
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Null when it was started alone.</summary>
    public required TrainingExperimentDto? Experiment { get; init; }

    /// <summary>Queued, Running, Completed or Failed.</summary>
    public required string State { get; init; }

    /// <summary>The sides that learn, see <see cref="ActorSides"/>, the hero first.</summary>
    public required IReadOnlyList<string> Sides { get; init; }

    /// <summary>The last one that has started. Null before the first one.</summary>
    public required TrainingStageDto? CurrentStage { get; init; }

    public required DateTimeOffset Created { get; init; }

    /// <summary>Over all stages.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>How many points for the charts are saved.</summary>
    public required int Points { get; init; }

    /// <summary>Only while the training is queued.</summary>
    public required QueuePlaceDto? Queue { get; init; }
}
