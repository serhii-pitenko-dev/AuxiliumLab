using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>Names are compared without case.</summary>
public sealed class PresetNameTakenException()
    : AppException(ErrorCodes.PresetNameTaken, "There is already a preset with this name.");
