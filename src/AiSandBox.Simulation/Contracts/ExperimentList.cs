namespace AiSandBox.Simulation.Contracts;

/// <summary>A page of the experiments.</summary>
/// <param name="Items">The newest first, then the highest id.</param>
/// <param name="Total">The number of all experiments, from the same moment.</param>
public sealed record ExperimentList(IReadOnlyList<ExperimentSummary> Items, int Total);
