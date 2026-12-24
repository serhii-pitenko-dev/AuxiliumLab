using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>Goes right, around blocks, and to the exit when it has seen it. The rules: <see cref="GoRightActor"/>.</summary>
internal sealed class GoRightDecisionMaker(long seed, IEnumerable<ActorId> actors) : IDecisionMaker
{
    // The side is the first number of the actor's own sequence and the only random number of this brain.
    private readonly Dictionary<ActorId, GoRightActor> states = actors.ToDictionary(
        actor => actor,
        actor => new GoRightActor(goesUp: new Pcg32(unchecked((ulong)seed), (ulong)actor.Value).Next(2) == 0));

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
