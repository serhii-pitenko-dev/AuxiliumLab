using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Answers with whatever the test returns or throws.</summary>
internal sealed class DelegateDecisionService(Func<Observation, ValueTask<IReadOnlyList<ActorDecision>>> decide)
    : IDecisionService, IEpisodeDecisions
{
    public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

    public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        IReadOnlyList<Observation> observations,
        CancellationToken cancellationToken) => decide(observations.Single());
}
