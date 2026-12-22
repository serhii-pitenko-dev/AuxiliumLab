using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class SeriesNotFoundException(long id)
    : AppException(ErrorCodes.SeriesNotFound, $"There is no series {id}.");
