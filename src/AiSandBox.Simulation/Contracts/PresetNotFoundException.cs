using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class PresetNotFoundException(long id)
    : AppException(ErrorCodes.PresetNotFound, $"There is no preset {id}.");
