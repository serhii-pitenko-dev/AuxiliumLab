namespace AiSandBox.Simulation.Contracts;

public enum LiveRunState
{
    /// <summary>Host makes the map or plays the episode.</summary>
    Running = 1,

    /// <summary>The episode has an outcome.</summary>
    Completed = 2,

    /// <summary>The brain or the engine threw, see <see cref="LiveRunFailure"/>.</summary>
    Failed = 3,

    /// <summary>Cancelled by the user before the episode had an outcome.</summary>
    Stopped = 4,
}
