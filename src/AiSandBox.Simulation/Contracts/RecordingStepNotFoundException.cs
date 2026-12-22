using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The recording exists, but it has fewer steps.</summary>
public sealed class RecordingStepNotFoundException(RecordingStep step, int lastStep) : AppException(
    ErrorCodes.RecordingStepNotFound,
    $"The recording of episode {step.Episode} of series {step.SeriesId} has no step {step.Step}, the last one is {lastStep}.");
