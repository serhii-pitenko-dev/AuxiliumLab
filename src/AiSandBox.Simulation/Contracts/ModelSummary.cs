namespace AiSandBox.Simulation.Contracts;

/// <summary>A trained model that can be chosen as a brain.</summary>
/// <param name="Id">The id of its training.</param>
/// <param name="Name">The name of its training.</param>
/// <param name="VisionRadius">The only one it can play with.</param>
/// <param name="TrainingFailed">It is the model of the last stage that was finished before the training failed.</param>
public sealed record ModelSummary(long Id, string Name, int VisionRadius, bool TrainingFailed);
