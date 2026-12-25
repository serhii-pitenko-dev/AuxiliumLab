using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>Names are compared without case.</summary>
public sealed class TrainingNameTakenException()
    : AppException(ErrorCodes.TrainingNameTaken, "There is already a training with this name.");
