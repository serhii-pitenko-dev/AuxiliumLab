using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>Names are compared without case.</summary>
/// <param name="name">The one that is taken, as the start would have given it.</param>
/// <param name="isOfTraining">True: it is the name of a variant, and a training has it. False: another experiment has it.</param>
public sealed class ExperimentNameTakenException(string name, bool isOfTraining)
    : AppException(
        ErrorCodes.ExperimentNameTaken,
        $"There is already {(isOfTraining ? "a training" : "an experiment")} with the name {name}.")
{
    public string Name { get; } = name;

    public bool IsOfTraining { get; } = isOfTraining;
}
