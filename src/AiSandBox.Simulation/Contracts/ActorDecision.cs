namespace AiSandBox.Simulation.Contracts;

public readonly record struct ActorDecision(ActorId ActorId, ActorAction Action)
{
    /// <summary>Null without a trained model and when <see cref="DecisionSetup.WithProbabilities"/> is off.</summary>
    public MoveProbabilities? Probabilities { get; init; }
}
