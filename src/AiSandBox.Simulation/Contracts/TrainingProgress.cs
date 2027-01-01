namespace AiSandBox.Simulation.Contracts;

/// <summary>A training as it was saved last. Only the time left is of now.</summary>
public sealed record TrainingProgress
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Null when it was started alone.</summary>
    public required TrainingExperiment? Experiment { get; init; }

    public required TrainingState State { get; init; }

    public required TrainingSettings Settings { get; init; }

    public required long Seed { get; init; }

    /// <summary>In their order.</summary>
    public required IReadOnlyList<TrainingStageProgress> Stages { get; init; }

    /// <summary>The learning parameters and versions that the trainer has reported. Null before its first stage.</summary>
    public required TrainerStarted? Trainer { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required DateTimeOffset? Started { get; init; }

    /// <summary>Only when the training is completed or failed.</summary>
    public required DateTimeOffset? Ended { get; init; }

    /// <summary>Whole seconds over all stages.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>The exact running time / the ended episodes, both over all stages, not rounded. Null when none has ended.</summary>
    public required double? SecondsPerEpisode { get; init; }

    /// <summary>Only while the training is running.</summary>
    public required TimeLeft? TimeLeft { get; init; }

    /// <summary>How many points are saved, see <see cref="IGetTrainingPoints"/>.</summary>
    public required int Points { get; init; }

    /// <summary>It is completed, because two stages one after another have not reached the threshold.</summary>
    public required bool ThresholdNotReached { get; init; }

    /// <summary>Only when the training is failed.</summary>
    public required TrainingFailure? Failure { get; init; }

    /// <summary>The sides that learn, the hero first.</summary>
    public required IReadOnlyList<LearningSideProgress> Sides { get; init; }

    /// <summary>The model that the opponent plays with; its id is in the settings. Null without one.</summary>
    public required UsedModel? OpponentModel { get; init; }

    /// <summary>At least one of its models can be chosen as a brain.</summary>
    public bool HasUsableModel => Sides.Any(side => side.HasUsableModel);

    /// <summary>Only while the training is queued.</summary>
    public required QueuePlace? Queue { get; init; }
}
