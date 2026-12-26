namespace AiSandBox.Simulation.Contracts;

/// <param name="Actions">One for each deciding actor, in their order. Every one is known.</param>
/// <param name="Learnings">How often each learning side has learned since the start of the training.</param>
/// <param name="Learned">Exactly the sides that have learned with this message, each once. Mostly empty.</param>
public sealed record TrainerActions(
    IReadOnlyList<ActorAction> Actions,
    IReadOnlyDictionary<ActorSide, int> Learnings,
    IReadOnlyDictionary<ActorSide, LearningFigures> Learned);
