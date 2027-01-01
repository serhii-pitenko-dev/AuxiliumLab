namespace AiSandBox.Simulation.Contracts;

/// <summary>The limits of an experiment, each value included. Its trainings have those of <see cref="TrainingLimits"/>.</summary>
public static class ExperimentLimits
{
    /// <summary>At the start. Later some can be deleted.</summary>
    public const int MinVariants = 2;

    /// <summary>As many as one chart can show.</summary>
    public const int MaxVariants = 10;

    public const int MinNameLength = 1;

    /// <summary>With the number of the variant, <c> v10</c>, it is still a name of a training.</summary>
    public const int MaxNameLength = TrainingLimits.MaxNameLength - 4;
}
