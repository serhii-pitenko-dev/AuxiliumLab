namespace AiSandBox.Simulation.Contracts;

/// <summary>The entry point to the brains of the actors.</summary>
public interface IDecisionService
{
    /// <summary>Returns a new decision session, used by one episode only.</summary>
    IEpisodeDecisions StartEpisode(DecisionSetup setup);
}
