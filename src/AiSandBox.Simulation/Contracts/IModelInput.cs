namespace AiSandBox.Simulation.Contracts;

/// <summary>The input of one actor in one episode, with its memory of what it has seen. Not thread-safe.</summary>
public interface IModelInput
{
    /// <summary>
    /// Remembers the observation and writes the input for the decision about it. Must be called for every observation of
    /// the actor, in their order.
    /// </summary>
    /// <param name="input">Exactly <see cref="IModelInputs.GetSize"/> numbers. All are written.</param>
    void Write(Observation observation, Span<float> input);
}
