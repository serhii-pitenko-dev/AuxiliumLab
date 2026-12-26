using AiSandBox.Decision.Contracts;
using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

internal sealed class TrainedModelLoader(IModelEvaluatorFactory evaluatorFactory) : ITrainedModelLoader
{
    public ITrainedModel Load(TrainedModelFile file)
    {
        if (!ModelInput.IsKnown(file.InputVersion))
        {
            throw new ModelUnreadableException($"it needs version {file.InputVersion} of the input, which does not exist");
        }

        var evaluator = evaluatorFactory.Load(file.Onnx);
        try
        {
            Check(evaluator, ModelInput.GetSize(file.InputVersion, file.VisionRadius));
            return new TrainedModel(evaluator, file.VisionRadius, file.InputVersion);
        }
        catch
        {
            evaluator.Dispose();
            throw;
        }
    }

    private static void Check(IModelEvaluator evaluator, int inputSize)
    {
        if (evaluator.InputSize != inputSize)
        {
            throw new ModelUnreadableException(
                $"it takes {evaluator.InputSize} numbers, but the input has {inputSize} with its vision radius");
        }

        // A weight that is not finite gives a number that is not finite also with an input of zeros.
        Span<float> logits = stackalloc float[ActionDraw.ActionCount];
        evaluator.Evaluate(new float[inputSize], logits);
        if (!TrainedModel.AreFinite(logits))
        {
            throw new ModelUnreadableException("it gives numbers that are not finite");
        }
    }
}
