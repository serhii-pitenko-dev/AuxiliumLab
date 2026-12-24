using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The file of a model cannot be used.</summary>
public sealed class ModelUnreadableException(string problem, Exception? innerException = null)
    : AppException(ErrorCodes.ModelUnreadable, $"The model cannot be used: {problem}.", innerException);
