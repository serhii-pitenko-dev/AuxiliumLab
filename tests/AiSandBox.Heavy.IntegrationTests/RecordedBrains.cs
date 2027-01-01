using System.Collections.Concurrent;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>Notes who was asked by Host for an episode, and every decision. The brains behind it stay the real ones.</summary>
internal sealed class RecordedBrains
{
    private readonly ConcurrentDictionary<long, Recorded> episodes = [];

    /// <summary>By the seed of the episode. Read it only when nothing is played.</summary>
    public IReadOnlyDictionary<long, Recorded> Episodes => episodes;

    /// <summary>In front of the ones that are registered.</summary>
    public void Register(IServiceCollection services)
    {
        var before = services.Last(service => service.ServiceType == typeof(IDecisionService)).ImplementationFactory!;
        services.AddSingleton<IDecisionService>(provider => new Service(this, (IDecisionService)before(provider)));
    }

    internal sealed record Recorded(DecisionSetup Setup, List<ActorDecision> Decisions);

    private sealed class Service(RecordedBrains owner, IDecisionService real) : IDecisionService
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup)
        {
            var recorded = new Recorded(setup, []);
            owner.episodes[setup.Seed] = recorded;
            return new Session(recorded, real.StartEpisode(setup));
        }
    }

    private sealed class Session(Recorded recorded, IEpisodeDecisions real) : IEpisodeDecisions
    {
        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
        {
            var decisions = await real.DecideAsync(observations, cancellationToken);
            recorded.Decisions.AddRange(decisions);
            return decisions;
        }
    }
}
