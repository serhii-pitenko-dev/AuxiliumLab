using System.Collections.Concurrent;
using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Tests.Shared;

/// <summary>
/// Stands for the ONNX runtime. Keeps every input that a model gets and makes one action certain. Everything else of a trained
/// model stays real: its loading, its memory, its input and the drawing of the action. For one episode at a time.
/// </summary>
/// <param name="visionRadius">Of all models that are loaded.</param>
/// <param name="choose">From the number of the decision, from 0, to the action.</param>
/// <param name="numbersPerCell">5 with version 1 of the input, 7 with version 2.</param>
internal sealed class ScriptedModel(int visionRadius, Func<int, ActorAction> choose, int numbersPerCell = 5) : IModelEvaluatorFactory
{
    private const float Certain = 1000;

    private readonly ConcurrentQueue<float[]> inputs = [];

    /// <summary>In the order of the decisions.</summary>
    public IReadOnlyList<float[]> Inputs => [.. inputs];

    public IModelEvaluator Load(byte[] onnx) => new Evaluator(this, visionRadius, numbersPerCell);

    private ActorAction Choose() => choose(inputs.Count);

    private sealed class Evaluator(ScriptedModel model, int visionRadius, int numbersPerCell) : IModelEvaluator
    {
        /// <summary>The formula of the spec, written a second time on purpose.</summary>
        public int InputSize => (numbersPerCell * ((2 * visionRadius) + 1) * ((2 * visionRadius) + 1)) + 6;

        public void Evaluate(ReadOnlySpan<float> input, Span<float> logits)
        {
            logits.Clear();

            // The size of the grid is never 0, except in the check of a model that is loaded.
            if (input[^4] == 0)
            {
                return;
            }

            logits[(int)model.Choose() - 1] = Certain;
            model.inputs.Enqueue(input.ToArray());
        }

        public void Dispose()
        {
        }
    }
}
