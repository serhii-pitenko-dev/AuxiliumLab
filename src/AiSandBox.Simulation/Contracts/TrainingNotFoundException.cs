using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class TrainingNotFoundException(long id)
    : AppException(ErrorCodes.TrainingNotFound, $"There is no training {id}.");
