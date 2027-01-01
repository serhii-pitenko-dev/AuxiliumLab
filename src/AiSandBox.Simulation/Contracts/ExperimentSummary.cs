namespace AiSandBox.Simulation.Contracts;

/// <summary>One line in the list of experiments.</summary>
/// <param name="VaryingSettings">In the order of the start.</param>
public sealed record ExperimentSummary(
    long Id,
    string Name,
    IReadOnlyList<VaryingSetting> VaryingSettings,
    DateTimeOffset Created,
    ExperimentStatus Status);
