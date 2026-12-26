namespace AiSandBox.Simulation.Contracts;

/// <summary>The end of a stage. Both have exactly the learning sides.</summary>
/// <param name="Onnx">The model of each side as an ONNX file, also when it has never learned. They have not been checked.</param>
/// <param name="Learnings">How often each side has learned since the start of the training.</param>
public sealed record TrainerModels(
    IReadOnlyDictionary<ActorSide, byte[]> Onnx, IReadOnlyDictionary<ActorSide, int> Learnings);
