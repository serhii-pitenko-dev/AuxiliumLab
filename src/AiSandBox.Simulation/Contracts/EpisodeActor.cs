namespace AiSandBox.Simulation.Contracts;

/// <summary>An actor of an episode that is viewed, also one that never acts.</summary>
/// <param name="Number">Of an enemy, from 1 on in the order of the ids. Null for the hero.</param>
/// <param name="HasModel">It plays with a trained model, also when that is deleted by now.</param>
public sealed record EpisodeActor(ActorId Id, ActorSide Side, int? Number, bool HasModel);
