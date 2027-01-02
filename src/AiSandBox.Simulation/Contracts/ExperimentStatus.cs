namespace AiSandBox.Simulation.Contracts;

/// <summary>The state of an experiment and its counts, for the list and for a single one. The only place that derives them.</summary>
/// <param name="Variants">The number at the start.</param>
/// <param name="Queued">How many trainings of it wait, as the three below of those that are left.</param>
/// <param name="Running">At most one.</param>
/// <param name="Completed">See above.</param>
/// <param name="Failed">See above.</param>
public sealed record ExperimentStatus(int Variants, int Queued, int Running, int Completed, int Failed)
{
    public ExperimentState State =>
        Queued + Running == 0 ? ExperimentState.Ended
        : Queued == Left ? ExperimentState.Queued
        : ExperimentState.Running;

    /// <summary>The trainings that were not deleted.</summary>
    public int Left => Queued + Running + Ended;

    /// <summary>Completed or failed.</summary>
    public int Ended => Completed + Failed;

    public int Deleted => Variants - Left;
}
