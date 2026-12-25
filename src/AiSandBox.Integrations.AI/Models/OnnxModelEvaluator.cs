using System.Buffers;
using AiSandBox.Decision.Contracts;
using Microsoft.ML.OnnxRuntime;

namespace AiSandBox.Integrations.AI.Models;

/// <summary>The session can be used by many threads at the same time; everything else belongs to one evaluation.</summary>
internal sealed class OnnxModelEvaluator(InferenceSession session, int inputSize) : IModelEvaluator
{
    public const string InputName = "input";
    public const string OutputName = "logits";
    public const int OutputSize = 9;

    private static readonly string[] InputNames = [InputName];
    private static readonly string[] OutputNames = [OutputName];
    private static readonly long[] OutputShape = [1, OutputSize];

    private readonly RunOptions runOptions = new();
    private readonly long[] inputShape = [1, inputSize];

    public int InputSize => inputSize;

    public void Evaluate(ReadOnlySpan<float> input, Span<float> logits)
    {
        if (input.Length != inputSize || logits.Length != OutputSize)
        {
            throw new ArgumentException(
                $"The model takes {inputSize} and gives {OutputSize} numbers, not {input.Length} and {logits.Length}.");
        }

        // The runtime needs memory that can be pinned, which a span does not promise. Input and output share one array.
        var numbers = ArrayPool<float>.Shared.Rent(inputSize + OutputSize);
        try
        {
            input.CopyTo(numbers);
            var output = numbers.AsMemory(inputSize, OutputSize);
            using (var inputValue = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance, numbers.AsMemory(0, inputSize), inputShape))
            using (var outputValue = OrtValue.CreateTensorValueFromMemory(
                OrtMemoryInfo.DefaultInstance, output, OutputShape))
            {
                session.Run(runOptions, InputNames, [inputValue], OutputNames, [outputValue]);
            }

            output.Span.CopyTo(logits);
        }
        finally
        {
            ArrayPool<float>.Shared.Return(numbers);
        }
    }

    public void Dispose()
    {
        runOptions.Dispose();
        session.Dispose();
    }
}
