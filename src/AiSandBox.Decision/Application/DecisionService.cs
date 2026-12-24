using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

/// <summary>Keeps no state of an episode: everything is in the session.</summary>
internal sealed class DecisionService : IDecisionService
{
    public IEpisodeDecisions StartEpisode(DecisionSetup setup)
    {
        var decisionMakers = new Dictionary<ActorId, IDecisionMaker>();
        foreach (var group in setup.Actors.GroupBy(actor => actor.Brain, actor => actor.Id))
        {
            IDecisionMaker decisionMaker = group.Key switch
            {
                BrainKind.Random => new RandomDecisionMaker(setup.Seed, group),
                BrainKind.GoRight => new GoRightDecisionMaker(setup.Seed, group),
                _ => throw new ArgumentOutOfRangeException(nameof(setup), group.Key, "Unknown brain."),
            };
            foreach (var actor in group)
            {
                decisionMakers.Add(actor, decisionMaker);
            }
        }

        return new EpisodeDecisions(decisionMakers);
    }
}
