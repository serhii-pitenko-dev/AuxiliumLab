using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>Goes to the hero that it sees or has seen. The rules: <see cref="ChaserActor"/>.</summary>
internal sealed class ChaserDecisionMaker(long seed, IEnumerable<ActorId> actors) : IDecisionMaker
{
    // Every actor has its own memory and its own sequence, as with the brain Random.
    private readonly Dictionary<ActorId, ChaserActor> states = actors.ToDictionary(
        actor => actor,
        actor => new ChaserActor(new Pcg32(unchecked((ulong)seed), (ulong)actor.Value)));

    public IReadOnlyList<ActorDecision> Decide(IReadOnlyList<Observation> observations)
    {
        var decisions = new ActorDecision[observations.Count];
        for (var index = 0; index < decisions.Length; index++)
        {
            var observation = observations[index];
            decisions[index] = new ActorDecision(observation.ActorId, states[observation.ActorId].Decide(observation));
        }

        return decisions;
    }
}
