using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The saved data of a recording or of a ready map has an unknown version or is damaged.</summary>
public sealed class RecordingUnreadableException(string problem, Exception? innerException = null)
    : AppException(ErrorCodes.RecordingUnreadable, $"The saved data cannot be read: {problem}.", innerException);
