using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Plays the given actions one after another and keeps what it got. For one episode.</summary>
internal sealed class ScriptedDecisionService(params ActorAction[] actions) : IDecisionService, IEpisodeDecisions
{
    public List<DecisionSetup> Setups { get; } = [];

    public List<Observation> Observations { get; } = [];

    /// <summary>Called before each decision with the observation.</summary>
    public Action<Observation>? OnDecide { get; init; }

    public IEpisodeDecisions StartEpisode(DecisionSetup setup)
    {
        Setups.Add(setup);
        return this;
    }

    public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        IReadOnlyList<Observation> observations,
        CancellationToken cancellationToken)
    {
        var observation = observations.Single();
        var action = actions[Observations.Count];
        Observations.Add(observation);
        OnDecide?.Invoke(observation);
        return ValueTask.FromResult<IReadOnlyList<ActorDecision>>([new(observation.ActorId, action)]);
    }
}
