namespace AiSandBox.Simulation.Contracts;

/// <summary>A trained model that can be chosen as a brain.</summary>
/// <param name="Id">The id of its training. Together with <paramref name="Side"/> it names the model.</param>
/// <param name="Name">The name of its training.</param>
/// <param name="Side">The one that it has learned for, the only one it can play.</param>
/// <param name="VisionRadius">The only one it can play with.</param>
/// <param name="SeesEnemies">
/// It was trained with enemies. Otherwise it can play the hero also with enemies, but does not see them.
/// </param>
/// <param name="TrainingFailed">It is the model of the last stage that was finished before the training failed.</param>
public sealed record ModelSummary(
    long Id, string Name, ActorSide Side, int VisionRadius, bool SeesEnemies, bool TrainingFailed);
