using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>There was never such a live run, another one has replaced it, or it was dropped.</summary>
public sealed class LiveRunNotFoundException(Guid id)
    : AppException(ErrorCodes.LiveRunNotFound, $"There is no live run {id}.");
