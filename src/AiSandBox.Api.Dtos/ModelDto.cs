namespace AiSandBox.Api.Dtos;

/// <summary>A trained model that can be chosen as a brain of its side. A training can have one for each side.</summary>
/// <param name="Id">The id of its training. Together with <paramref name="Side"/> it names the model.</param>
/// <param name="Name">The name of its training.</param>
/// <param name="Side"><see cref="ActorSides.Hero"/> or <see cref="ActorSides.Enemy"/>: the only one it can play.</param>
/// <param name="VisionRadius">The only one it can play with.</param>
/// <param name="SeesEnemies">False: it can play the hero also with enemies, but does not see them.</param>
/// <param name="TrainingFailed">It is the model of the last stage that was finished before the training failed.</param>
public sealed record ModelDto(
    long Id, string Name, string Side, int VisionRadius, bool SeesEnemies, bool TrainingFailed);
