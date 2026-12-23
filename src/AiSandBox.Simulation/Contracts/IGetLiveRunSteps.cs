namespace AiSandBox.Simulation.Contracts;

public interface IGetLiveRunSteps
{
    /// <summary>
    /// Returns those of the steps <paramref name="from"/> to <paramref name="from"/> + <paramref name="take"/> - 1 that were
    /// played until now. Keeps the live run like <see cref="IGetLiveRun"/>.
    /// </summary>
    /// <param name="id">Of the live run.</param>
    /// <param name="from">At least 1.</param>
    /// <param name="take">At least 1.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    StepPage Execute(Guid id, int from, int take);
}
