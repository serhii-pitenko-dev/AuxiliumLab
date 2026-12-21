using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

/// <summary>The decision session of one episode.</summary>
internal sealed class EpisodeDecisions(IDecisionMaker decisionMaker) : IEpisodeDecisions
{
    public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        IReadOnlyList<Observation> observations,
        CancellationToken cancellationToken) =>
        ValueTask.FromResult(decisionMaker.Decide(observations));
}
