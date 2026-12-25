using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Contracts;

public interface IModelEvaluatorFactory
{
    /// <summary>The caller disposes the evaluator.</summary>
    /// <param name="onnx">
    /// A model as <c>contracts/trainer.proto</c> describes it: from any number of inputs to one number for each action.
    /// </param>
    /// <exception cref="ModelUnreadableException">The file is damaged or has other inputs or outputs.</exception>
    IModelEvaluator Load(byte[] onnx);
}
