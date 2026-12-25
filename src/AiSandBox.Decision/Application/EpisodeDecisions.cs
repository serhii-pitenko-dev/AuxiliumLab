using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

/// <summary>The decision session of one episode.</summary>
/// <param name="decisionMakers">The brain of every actor. Actors with the same brain share one instance.</param>
internal sealed class EpisodeDecisions(IReadOnlyDictionary<ActorId, IDecisionMaker> decisionMakers) : IEpisodeDecisions
{
    /// <summary>The brain of all actors. Null when they have different ones.</summary>
    private readonly IDecisionMaker? only = decisionMakers.Values.Distinct().Take(2).ToArray() is [var single] ? single : null;

    public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        IReadOnlyList<Observation> observations,
        CancellationToken cancellationToken) =>
        ValueTask.FromResult(only is null ? DecideByBrain(observations) : only.Decide(observations));

    /// <summary>Calls each brain once with the observations of its actors. Some of the actors can be missing.</summary>
    private ActorDecision[] DecideByBrain(IReadOnlyList<Observation> observations)
    {
        var decisions = new ActorDecision[observations.Count];
        foreach (var group in Enumerable.Range(0, observations.Count)
            .GroupBy(index => decisionMakers[observations[index].ActorId]))
        {
            int[] indexes = [.. group];
            var decided = group.Key.Decide([.. indexes.Select(index => observations[index])]);
            for (var item = 0; item < indexes.Length; item++)
            {
                decisions[indexes[item]] = decided[item];
            }
        }

        return decisions;
    }
}
