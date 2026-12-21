namespace AiSandBox.Simulation.Contracts;

public enum EpisodeOutcome
{
    /// <summary>Success: the actor is in the cell of the exit.</summary>
    ExitReached = 1,

    /// <summary>Failure: the maximum number of turns is used up.</summary>
    TurnLimitReached = 2,
}
