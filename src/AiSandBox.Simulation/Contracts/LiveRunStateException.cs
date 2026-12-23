using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The state of the live run does not allow the command.</summary>
public sealed class LiveRunStateException(Guid id, LiveRunState state)
    : AppException(ErrorCodes.LiveRunStateConflict, $"Live run {id} is {state}, which does not allow this command.");
