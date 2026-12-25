namespace AiSandBox.Simulation.Contracts;

public enum EpisodeOutcome
{
    /// <summary>Success: the hero is in the cell of the exit.</summary>
    ExitReached = 1,

    /// <summary>Failure: the maximum number of turns is used up.</summary>
    TurnLimitReached = 2,

    /// <summary>Failure: the hero and an enemy are in the same cell.</summary>
    Caught = 3,
}
