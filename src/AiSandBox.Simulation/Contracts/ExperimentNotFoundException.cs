using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class ExperimentNotFoundException(long id)
    : AppException(ErrorCodes.ExperimentNotFound, $"There is no experiment {id}.");
