using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The trainer cannot be reached or is busy with another training.</summary>
public sealed class TrainerNotAvailableException(string problem, Exception? innerException = null)
    : AppException(ErrorCodes.TrainerNotAvailable, $"The trainer is not available: {problem}.", innerException);
