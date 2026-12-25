using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;
using Microsoft.ML.OnnxRuntime;

namespace AiSandBox.Integrations.AI.Models;

internal sealed class OnnxModelEvaluatorFactory : IModelEvaluatorFactory
{
    public IModelEvaluator Load(byte[] onnx)
    {
        ArgumentNullException.ThrowIfNull(onnx);
        if (onnx.Length == 0)
        {
            throw new ModelUnreadableException("the file is empty");
        }

        var session = CreateSession(onnx);
        try
        {
            return new OnnxModelEvaluator(session, GetInputSize(session));
        }
        catch
        {
            session.Dispose();
            throw;
        }
    }

    private static InferenceSession CreateSession(byte[] onnx)
    {
        using var options = new SessionOptions
        {
            // A model is small, and the episodes already run in parallel: each evaluation stays on the thread that asks.
            IntraOpNumThreads = 1,
            InterOpNumThreads = 1,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            // It would write to the console itself; every error is also an exception.
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_FATAL,
        };
        try
        {
            return new InferenceSession(onnx, options);
        }
        catch (OnnxRuntimeException exception)
        {
            throw new ModelUnreadableException("it is no valid ONNX file", exception);
        }
    }

    /// <summary>Checks the inputs and outputs against <c>StageModel</c> of the contract.</summary>
    private static int GetInputSize(InferenceSession session)
    {
        var inputSize = GetWidth(session.InputMetadata, OnnxModelEvaluator.InputName, "input");
        var outputSize = GetWidth(session.OutputMetadata, OnnxModelEvaluator.OutputName, "output");
        return outputSize == OnnxModelEvaluator.OutputSize
            ? inputSize
            : throw new ModelUnreadableException(
                $"its output has {outputSize} numbers, but must have {OnnxModelEvaluator.OutputSize}");
    }

    private static int GetWidth(IReadOnlyDictionary<string, NodeMetadata> nodes, string name, string kind)
    {
        // The number of rows is not fixed, which is a dimension below 0. A fixed number other than 1 could not be used.
        if (nodes.Count == 1
            && nodes.TryGetValue(name, out var node)
            && node.IsTensor
            && node.ElementDataType == Microsoft.ML.OnnxRuntime.Tensors.TensorElementType.Float
            && node.Dimensions is [< 0 or 1, > 0 and var width])
        {
            return width;
        }

        throw new ModelUnreadableException($"it must have exactly one {kind}, \"{name}\", with rows of 32-bit numbers");
    }
}
