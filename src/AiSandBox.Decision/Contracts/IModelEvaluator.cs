namespace AiSandBox.Decision.Contracts;

/// <summary>Calculates the numbers of one loaded model. Thread-safe, except <see cref="IDisposable.Dispose"/>.</summary>
public interface IModelEvaluator : IDisposable
{
    /// <summary>How many numbers one input has.</summary>
    int InputSize { get; }

    /// <param name="input"><see cref="InputSize"/> numbers.</param>
    /// <param name="logits">
    /// Gets one number for each action, in the order of the numbers of <c>ActorAction</c>. They are not checked: a damaged
    /// model can give numbers that are not finite.
    /// </param>
    void Evaluate(ReadOnlySpan<float> input, Span<float> logits);
}
