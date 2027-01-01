using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

/// <summary>Keeps no state of an episode: everything is in the session.</summary>
internal sealed class DecisionService : IDecisionService
{
    public IEpisodeDecisions StartEpisode(DecisionSetup setup)
    {
        var decisionMakers = new Dictionary<ActorId, IDecisionMaker>();

        // The model is null with every other brain. The settings that actors with one brain can have different are in their setups.
        foreach (var group in setup.Actors.GroupBy(actor => (actor.Brain, actor.Model)))
        {
            var ids = group.Select(actor => actor.Id);
            IDecisionMaker decisionMaker = group.Key.Brain switch
            {
                BrainKind.Random => new RandomDecisionMaker(setup.Seed, ids),
                BrainKind.GoRight => new GoRightDecisionMaker(setup.Seed, ids),
                BrainKind.Chaser => new ChaserDecisionMaker(setup.Seed, ids),
                BrainKind.TrainedModel => new TrainedModelDecisionMaker(
                    setup.Seed, group, GetModel(group.Key.Model), setup.WithProbabilities),
                _ => throw new ArgumentOutOfRangeException(nameof(setup), group.Key.Brain, "Unknown brain."),
            };
            foreach (var actor in group)
            {
                decisionMakers.Add(actor.Id, decisionMaker);
            }
        }

        return new EpisodeDecisions(decisionMakers);
    }

    /// <summary>Every model comes from <see cref="TrainedModelLoader"/>; Simulation only passes it on.</summary>
    private static TrainedModel GetModel(ITrainedModel? model) => model as TrainedModel
        ?? throw new ArgumentException("The brain TrainedModel needs a model of the loader.", nameof(model));
}
