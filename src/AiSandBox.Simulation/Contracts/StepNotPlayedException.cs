using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The live run exists, but this step was not played, or not yet. Step 0 is the map, which has to be made first.</summary>
public sealed class StepNotPlayedException(Guid id, int step)
    : AppException(ErrorCodes.StepNotPlayed, $"Step {step} of live run {id} was not played.");
