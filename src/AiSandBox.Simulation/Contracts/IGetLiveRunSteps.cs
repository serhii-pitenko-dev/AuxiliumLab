namespace AiSandBox.Simulation.Contracts;

public interface IGetLiveRunSteps
{
    /// <summary>
    /// Returns those of the asked steps that were played until now. Keeps the live run like <see cref="IGetLiveRun"/>.
    /// </summary>
    /// <param name="id">Of the live run.</param>
    /// <param name="range">Within its limits.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    /// <exception cref="InvalidEpisodeSetupException">
    /// <see cref="StepRange.Actor"/> is no actor of the episode. Not thrown before there is a map: until then the answer has no steps.
    /// </exception>
    StepPage Execute(Guid id, StepRange range);
}
