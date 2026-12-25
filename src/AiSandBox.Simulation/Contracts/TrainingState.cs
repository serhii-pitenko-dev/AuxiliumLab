namespace AiSandBox.Simulation.Contracts;

/// <summary>The numbers are saved in the database.</summary>
public enum TrainingState
{
    /// <summary>Waits for its turn.</summary>
    Queued = 1,

    /// <summary>Plays and learns.</summary>
    Running = 2,

    /// <summary>All stages are done, or two of them one after another have not reached the threshold.</summary>
    Completed = 3,

    /// <summary>Ended by an error, see <see cref="TrainingFailure"/>.</summary>
    Failed = 4,
}
