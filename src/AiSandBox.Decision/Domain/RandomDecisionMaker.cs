using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>Chooses one of the actions with equal probability and does not look at the map.</summary>
internal sealed class RandomDecisionMaker(long seed, IEnumerable<ActorId> actors) : IDecisionMaker
{
    // The order is part of what a seed means: changing it gives other episodes for the same seeds.
    private static readonly ActorAction[] Actions =
    [
        ActorAction.Up, ActorAction.Down, ActorAction.Left, ActorAction.Right, ActorAction.Stay,
        ActorAction.UpLeft, ActorAction.UpRight, ActorAction.DownLeft, ActorAction.DownRight,
    ];

    // Every actor has its own sequence, so its actions do not depend on the other actors.
    private readonly Dictionary<ActorId, Pcg32> generators = actors.ToDictionary(
        actor => actor,
        actor => new Pcg32(unchecked((ulong)seed), (ulong)actor.Value));

    /// <summary>One of the nine actions, with exactly one random number.</summary>
    public static ActorAction Draw(Pcg32 generator) => Actions[generator.Next((uint)Actions.Length)];

    public IReadOnlyList<ActorDecision> Decide(IReadOnlyList<Observation> observations)
    {
        var decisions = new ActorDecision[observations.Count];
        for (var index = 0; index < decisions.Length; index++)
        {
            var actor = observations[index].ActorId;
            decisions[index] = new ActorDecision(actor, Draw(generators[actor]));
        }

        return decisions;
    }
}
