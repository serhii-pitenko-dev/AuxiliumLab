namespace AiSandBox.Api.Dtos;

/// <param name="Code">The error code.</param>
/// <param name="Step">The step that failed: the last applied one + 1.</param>
/// <param name="TraceId">Finds the exception in the log of Host, 32 characters.</param>
public sealed record LiveRunFailureDto(string Code, int Step, string? TraceId);
