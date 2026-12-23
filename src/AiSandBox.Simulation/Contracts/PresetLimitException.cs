using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class PresetLimitException()
    : AppException(ErrorCodes.PresetLimitReached, $"There are already {PresetLimits.MaxPresets} presets.");
