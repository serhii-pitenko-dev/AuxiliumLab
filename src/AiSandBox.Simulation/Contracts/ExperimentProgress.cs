namespace AiSandBox.Simulation.Contracts;

/// <summary>An experiment with all its trainings as they were saved at one moment. Only the time left is of now.</summary>
public sealed record ExperimentProgress
{
    public required long Id { get; init; }

    public required string Name { get; init; }

    /// <summary>In the order of the start.</summary>
    public required IReadOnlyList<VaryingSetting> VaryingSettings { get; init; }

    public required DateTimeOffset Created { get; init; }

    public required ExperimentStatus Status { get; init; }

    /// <summary>Only while a training of it runs.</summary>
    public required ExperimentTimeLeft? TimeLeft { get; init; }

    /// <summary>Those that are left, in the order of their numbers; at least one.</summary>
    public required IReadOnlyList<VariantProgress> Variants { get; init; }
}

/// <param name="Variant">The number of the training in the experiment, from 1.</param>
public sealed record VariantProgress(int Variant, TrainingProgress Training);

/// <summary>How long the rest of an experiment will roughly take.</summary>
/// <param name="Seconds">Not rounded. Null: it is not known yet.</param>
public sealed record ExperimentTimeLeft(double? Seconds);
