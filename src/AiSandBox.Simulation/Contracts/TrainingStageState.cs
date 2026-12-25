namespace AiSandBox.Simulation.Contracts;

/// <summary>The numbers are saved in the database.</summary>
public enum TrainingStageState
{
    Waiting = 1,

    /// <summary>Also the stage in which a training has failed.</summary>
    Running = 2,

    /// <summary>Finished, with enough found exits.</summary>
    Reached = 3,

    /// <summary>Finished, with too few found exits.</summary>
    NotReached = 4,
}
