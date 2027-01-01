namespace AiSandBox.Api.Dtos;

/// <summary>An actor of an episode that is viewed, also one that never acts.</summary>
/// <param name="Id">Of its object on the map.</param>
/// <param name="Side">One of <see cref="ActorSides"/>.</param>
/// <param name="Number">Of an enemy, from 1 on. Null for the hero.</param>
/// <param name="HasModel">It plays with a trained model, also when that is deleted by now.</param>
public sealed record ViewedActorDto(int Id, string Side, int? Number, bool HasModel);
