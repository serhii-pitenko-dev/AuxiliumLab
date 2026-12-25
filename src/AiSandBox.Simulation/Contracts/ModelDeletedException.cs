using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The live run cannot be saved: its model is deleted, and the series would need it.</summary>
public sealed class ModelDeletedException(long modelId)
    : AppException(ErrorCodes.ModelDeleted, $"The model {modelId} of the live run is deleted.");
