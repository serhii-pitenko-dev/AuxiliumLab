namespace AiSandBox.Simulation.Contracts;

/// <summary>A page of the trainings.</summary>
/// <param name="Items">The highest id first.</param>
/// <param name="Total">The number of all trainings, from the same moment.</param>
public sealed record TrainingList(IReadOnlyList<TrainingSummary> Items, int Total);
