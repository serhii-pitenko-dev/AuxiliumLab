namespace AiSandBox.Api.Dtos;

/// <summary>A side that learns in a training.</summary>
/// <param name="Side"><see cref="ActorSides.Hero"/> or <see cref="ActorSides.Enemy"/>.</param>
/// <param name="Learnings">How often it has learned. Null when it was not counted, in old trainings.</param>
/// <param name="HasUsableModel">Its model can be chosen as a brain of this side.</param>
/// <param name="SeesEnemies">See <see cref="ModelDto"/>.</param>
public sealed record TrainingSideDto(string Side, int? Learnings, bool HasUsableModel, bool SeesEnemies);
