namespace AiSandBox.Simulation.Contracts;

/// <summary>The decision session of one episode.</summary>
public interface IEpisodeDecisions
{
    /// <summary>
    /// Takes the observations of all actors that act in this step and returns exactly one decision for each of them.
    /// </summary>
    ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        IReadOnlyList<Observation> observations,
        CancellationToken cancellationToken);
}
