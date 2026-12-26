namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The end of a decision of the trainer: its actor decides again in the same step, or its episode has ended. With the end of an
/// episode all open decisions of its game are completed in the same step.
/// </summary>
/// <param name="Reward">Everything since the decision, also from the turns of other actors.</param>
/// <param name="Ended">The episode has ended.</param>
public readonly record struct CompletedDecision(int Game, ActorId ActorId, float Reward, bool Ended);
