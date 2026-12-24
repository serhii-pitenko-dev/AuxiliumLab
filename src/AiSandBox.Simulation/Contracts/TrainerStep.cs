namespace AiSandBox.Simulation.Contracts;

/// <summary>What the last actions did: one step of every game, in the order of the games.</summary>
/// <param name="Inputs">For the next action of every game. Of an ended game: the first input of its next episode.</param>
/// <param name="Rewards">One for each game.</param>
/// <param name="Ended">For each game, whether the step ended its episode.</param>
/// <param name="LastInputs">The last input of the ended episodes only, in the order of their games.</param>
public readonly record struct TrainerStep(
    ReadOnlyMemory<float> Inputs,
    ReadOnlyMemory<float> Rewards,
    ReadOnlyMemory<bool> Ended,
    ReadOnlyMemory<float> LastInputs);
