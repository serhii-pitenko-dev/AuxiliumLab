namespace AiSandBox.Simulation.Contracts;

/// <summary>The numbers are saved in the database.</summary>
public enum TrainingStageState
{
    Waiting = 1,

    /// <summary>Also the stage in which a training has failed.</summary>
    Running = 2,

    /// <summary>Finished, with enough success of the side that learns.</summary>
    Reached = 3,

    /// <summary>Finished, with too little success.</summary>
    NotReached = 4,

    /// <summary>Finished in a training in which both sides learn: it has no threshold.</summary>
    Finished = 5,
}
