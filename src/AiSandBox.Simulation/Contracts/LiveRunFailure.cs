namespace AiSandBox.Simulation.Contracts;

/// <summary>Why a live run is <see cref="LiveRunState.Failed"/>. The exception itself is only in the log.</summary>
/// <param name="Code">The error code of the exception, a general one when it has none.</param>
/// <param name="Step">The step that failed: the last applied one + 1.</param>
/// <param name="TraceId">
/// The one of the log line with the exception, 32 characters. Null when the live run was started outside of any trace.
/// </param>
public sealed record LiveRunFailure(string Code, int Step, string? TraceId);
