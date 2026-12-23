using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class LastPresetException()
    : AppException(ErrorCodes.LastPreset, "The last preset cannot be deleted.");
