namespace AiSandBox.Simulation.Contracts;

/// <summary>An actor that waits for an action of the trainer.</summary>
/// <param name="Side">One of the sides that learn.</param>
/// <param name="Input">As many numbers as the side has in <see cref="LearningSide.InputSize"/>.</param>
public readonly record struct DecidingActor(int Game, ActorId ActorId, ActorSide Side, ReadOnlyMemory<float> Input);
