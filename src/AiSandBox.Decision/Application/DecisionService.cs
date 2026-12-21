using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

/// <summary>Keeps no state of an episode: everything is in the session.</summary>
internal sealed class DecisionService : IDecisionService
{
    public IEpisodeDecisions StartEpisode(DecisionSetup setup)
    {
        foreach (var actor in setup.Actors)
        {
            if (actor.Brain != BrainKind.Random)
            {
                throw new ArgumentOutOfRangeException(nameof(setup), actor.Brain, "Unknown brain.");
            }
        }

        return new EpisodeDecisions(new RandomDecisionMaker(setup.Seed, setup.Actors.Select(actor => actor.Id)));
    }
}
