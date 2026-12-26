namespace AiSandBox.Simulation.Contracts;

/// <summary>Makes the numbers that a model gets, in a training as in play.</summary>
public interface IModelInputs
{
    /// <summary>How many numbers one input has. The same for both sides.</summary>
    /// <param name="version">One of <see cref="ModelInputVersion"/>.</param>
    int GetSize(int version, int visionRadius);

    /// <summary>Returns a new object with an empty memory, for one actor in one episode only.</summary>
    /// <param name="version">One of <see cref="ModelInputVersion"/> that the side can have.</param>
    IModelInput StartEpisode(int version, ActorSide side, int visionRadius, int actorSpeed);
}
