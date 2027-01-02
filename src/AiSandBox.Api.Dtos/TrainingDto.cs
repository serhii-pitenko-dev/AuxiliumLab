namespace AiSandBox.Api.Dtos;

/// <summary>A training with its settings and its progress, as it was saved last. Only the time left is of now.</summary>
public sealed record TrainingDto
{
    /// <summary>Also the id of its models, one for each side that learns.</summary>
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Null when it was started alone.</summary>
    public required TrainingExperimentDto? Experiment { get; init; }

    /// <summary>Queued, Running, Completed or Failed.</summary>
    public required string State { get; init; }

    /// <summary>Who learns, one of <see cref="TrainingOptionsDto.Modes"/>.</summary>
    public required string Learns { get; init; }

    /// <summary>After how many learnings the sides change. Null unless they learn in turns.</summary>
    public required int? LearningsPerPhase { get; init; }

    /// <summary>The sides that learn, the hero first.</summary>
    public required IReadOnlyList<TrainingSideDto> Sides { get; init; }

    public required int BlockSharePercent { get; init; }

    public required int ActorSpeed { get; init; }

    /// <summary>Of the hero, in cells. -1: the whole map.</summary>
    public required int VisionRadius { get; init; }

    /// <summary>Of the hero. Null when it learns.</summary>
    public required string? Brain { get; init; }

    /// <summary>Of the hero, only with the brain TrainedModel.</summary>
    public required long? ModelId { get; init; }

    /// <summary>The current one, or the last one of a deleted model. Only with a model of the hero.</summary>
    public required string? ModelName { get; init; }

    public required bool ModelDeleted { get; init; }

    public required EnemiesDto Enemies { get; init; }

    /// <summary>Null when the hero does not learn, as the three below.</summary>
    public required decimal? ExitReward { get; init; }

    /// <summary>Null also without enemies.</summary>
    public required decimal? CaughtPenalty { get; init; }

    public required decimal? Penalty { get; init; }

    /// <summary>For every single hit into a wall. 0 in a training from before it had a price.</summary>
    public required decimal? WallPenalty { get; init; }

    /// <summary>Null when the enemies do not learn.</summary>
    public required EnemyRewardsDto? EnemyRewards { get; init; }

    /// <summary>Null when both sides learn. The one of a single stage is in <see cref="Stages"/>.</summary>
    public required int? ThresholdPercent { get; init; }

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

    /// <summary>The exact running time / the ended episodes, both over all stages, not rounded. Null when none has ended.</summary>
    public required double? SecondsPerEpisode { get; init; }

    /// <summary>Only while the training is running.</summary>
    public required TimeLeftDto? TimeLeft { get; init; }

    /// <summary>How many points for the charts are saved.</summary>
    public required int Points { get; init; }

    /// <summary>It is completed, because two stages one after another have not reached the threshold.</summary>
    public required bool ThresholdNotReached { get; init; }

    /// <summary>Only of a failed training.</summary>
    public required TrainingFailureDto? Failure { get; init; }

    /// <summary>At least one of its models can be chosen as a brain.</summary>
    public required bool HasUsableModel { get; init; }

    /// <summary>Only while the training is queued.</summary>
    public required QueuePlaceDto? Queue { get; init; }
}
