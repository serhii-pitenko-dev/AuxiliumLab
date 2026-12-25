namespace AiSandBox.Simulation.Contracts;

/// <param name="Onnx">The file as the trainer has sent it.</param>
/// <param name="VisionRadius">The radius it was trained with.</param>
/// <param name="InputVersion">The <see cref="IModelInputs.Version"/> it was trained with.</param>
public sealed record TrainedModelFile(byte[] Onnx, int VisionRadius, int InputVersion);
