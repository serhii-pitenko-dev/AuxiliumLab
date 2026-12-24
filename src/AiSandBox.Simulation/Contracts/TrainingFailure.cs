namespace AiSandBox.Simulation.Contracts;

/// <param name="Time">When it was noticed.</param>
/// <param name="Stage">The number of the stage, from 1. Null when the training failed before its first stage.</param>
/// <param name="Episodes">Those of this stage that were saved last. Null without a stage.</param>
/// <param name="TraceId">Finds the line in the log. Null when Host or the database went down.</param>
/// <param name="TrainerText">
/// What the trainer has reported, at most the last <see cref="TrainingLimits.MaxTrainerTextLength"/> characters. Null when it
/// has reported nothing.
/// </param>
public sealed record TrainingFailure(
    TrainingFailureReason Reason,
    DateTimeOffset Time,
    int? Stage,
    long? Episodes,
    string? TraceId,
    string? TrainerText);
