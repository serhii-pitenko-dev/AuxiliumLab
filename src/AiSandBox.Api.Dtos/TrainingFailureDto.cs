namespace AiSandBox.Api.Dtos;

/// <param name="Code">TrainerNotAvailable, TrainerFailed, Interrupted or EngineFailed.</param>
/// <param name="Time">When it was noticed.</param>
/// <param name="Stage">The number of the stage. Null when the training failed before its first stage.</param>
/// <param name="Episodes">Those of this stage that were saved last. Null without a stage.</param>
/// <param name="TraceId">Finds the line in the log of Host, 32 characters. Null for Interrupted.</param>
/// <param name="TrainerText">
/// The end of what the trainer has reported: text of a program, to be shown as plain text. Null when it has reported nothing.
/// </param>
public sealed record TrainingFailureDto(
    string Code, DateTimeOffset Time, int? Stage, long? Episodes, string? TraceId, string? TrainerText);
