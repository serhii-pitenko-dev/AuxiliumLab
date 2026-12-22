using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class RecordingNotFoundException(long seriesId, int episode)
    : AppException(ErrorCodes.RecordingNotFound, $"Series {seriesId} has no recording of episode {episode}.");
