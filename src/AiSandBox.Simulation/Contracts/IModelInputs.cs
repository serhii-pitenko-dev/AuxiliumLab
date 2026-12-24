namespace AiSandBox.Simulation.Contracts;

/// <summary>Makes the numbers that a model gets, in a training as in play.</summary>
public interface IModelInputs
{
    /// <summary>Raised with every change of the input. A model works only with the version it was trained with.</summary>
    int Version { get; }

    /// <summary>How many numbers one input has.</summary>
    int GetSize(int visionRadius);

    /// <summary>Returns a new object with an empty memory, for one actor in one episode only.</summary>
    IModelInput StartEpisode(int visionRadius, int actorSpeed);
}
