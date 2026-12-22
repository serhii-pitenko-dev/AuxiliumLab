using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The state of the series does not allow the command.</summary>
public sealed class SeriesStateException(long id, SeriesState state)
    : AppException(ErrorCodes.SeriesStateConflict, $"Series {id} is {state}, which does not allow this command.");
