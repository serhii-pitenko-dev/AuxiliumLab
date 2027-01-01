namespace AiSandBox.Simulation.Contracts;

/// <summary>One line in a list of trainings.</summary>
public sealed record TrainingSummary
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Null when it was started alone.</summary>
    public required TrainingExperiment? Experiment { get; init; }

    public required TrainingState State { get; init; }

    public required TrainingSettings Settings { get; init; }

    /// <summary>The last one that has started. Null before the first one.</summary>
    public required TrainingStageProgress? CurrentStage { get; init; }

    public required DateTimeOffset Created { get; init; }

    /// <summary>Whole seconds over all stages.</summary>
    public required long RunningSeconds { get; init; }

    /// <summary>How many points are saved, see <see cref="IGetTrainingPoints"/>.</summary>
    public required int Points { get; init; }

    /// <summary>Only while the training is queued.</summary>
    public required QueuePlace? Queue { get; init; }
}
