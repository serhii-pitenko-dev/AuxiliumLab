namespace AiSandBox.Simulation.Contracts;

public interface IGetLiveRunState
{
    /// <summary>Returns the map as it was after a step, with what the actor sees. Keeps the live run like <see cref="IGetLiveRun"/>.</summary>
    /// <param name="id">Of the live run.</param>
    /// <param name="stepNumber">At least 0; 0 is the initial state.</param>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    /// <exception cref="StepNotPlayedException">
    /// The step was not played, or not yet. Also step 0 when there is no map, or not yet.
    /// </exception>
    ViewedState Execute(Guid id, int stepNumber);
}
