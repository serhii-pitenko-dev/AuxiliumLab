namespace AiSandBox.Simulation.Contracts;

/// <summary>Follows from the states of the trainings that are left, see <see cref="ExperimentStatus"/>. Not saved.</summary>
public enum ExperimentState
{
    /// <summary>All wait, also when others were deleted.</summary>
    Queued,

    /// <summary>One runs, or some have ended and the others wait.</summary>
    Running,

    /// <summary>None waits or runs, also after the experiment was stopped.</summary>
    Ended,
}
