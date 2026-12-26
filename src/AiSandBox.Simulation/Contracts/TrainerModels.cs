namespace AiSandBox.Simulation.Contracts;

/// <summary>The end of a stage. The first two have exactly the learning sides.</summary>
/// <param name="Onnx">The model of each side as an ONNX file, also when it has never learned. They have not been checked.</param>
/// <param name="Learnings">How often each side has learned since the start of the training.</param>
/// <param name="Learned">Exactly the sides that have learned with the last step.</param>
public sealed record TrainerModels(
    IReadOnlyDictionary<ActorSide, byte[]> Onnx,
    IReadOnlyDictionary<ActorSide, int> Learnings,
    IReadOnlyDictionary<ActorSide, LearningFigures> Learned);
