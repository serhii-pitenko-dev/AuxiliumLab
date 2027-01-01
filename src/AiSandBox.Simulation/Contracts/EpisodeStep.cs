namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// One applied step. <see cref="Number"/> and <see cref="Turn"/> start at 1; the numbers go on over the steps of all actors.
/// <see cref="Changes"/> is empty when nothing
/// in the world changed; otherwise applying it to the state before the step gives the state after it.
/// </summary>
public sealed record EpisodeStep(
    int Number,
    int Turn,
    ActorId ActorId,
    ActorAction Action,
    StepResult Result,
    IReadOnlyList<ObjectMove> Changes)
{
    /// <summary>
    /// The actor has walked into a block or over the edge of the map: not into the exit or another actor. Only for the reward of a
    /// training, so it is neither in a recording nor in the API.
    /// </summary>
    public bool HitWall { get; init; }

    /// <summary>
    /// Those from which <see cref="Action"/> was drawn. Null: the actor has no trained model, or nobody has asked for them
    /// (<see cref="EpisodeSetup.WithProbabilities"/>).
    /// </summary>
    public MoveProbabilities? Probabilities { get; init; }
}
