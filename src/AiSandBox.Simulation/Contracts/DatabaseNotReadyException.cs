using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The database cannot be used now. A command has changed nothing.</summary>
public sealed class DatabaseNotReadyException()
    : AppException(ErrorCodes.DatabaseNotReady, "The database is not ready.");
