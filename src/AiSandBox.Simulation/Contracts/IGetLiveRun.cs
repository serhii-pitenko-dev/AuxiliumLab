namespace AiSandBox.Simulation.Contracts;

/// <summary>Reads the live run from memory. A read keeps one that has ended for another ten minutes.</summary>
public interface IGetLiveRun
{
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    LiveRun Execute(Guid id);

    /// <summary>The one that is kept now, null when there is none.</summary>
    LiveRun? ExecuteForCurrent();
}
