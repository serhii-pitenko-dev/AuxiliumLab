using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The database failed or did not answer. When something was being saved, it is unknown whether it was saved.
/// Has no inner exception: that could contain a part of the connection string and would get into the log.
/// </summary>
/// <param name="reason">Gets into the log, so it must not contain a part of the connection string.</param>
public sealed class DatabaseLostException(string reason)
    : AppException(ErrorCodes.DatabaseLost, $"The database is lost: {reason}")
{
    public string Reason { get; } = reason;

    /// <summary>True when it is certain that nothing was saved, because the save had not started yet.</summary>
    internal bool NothingSaved { get; init; }
}
