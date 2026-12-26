using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The model of one side after the last finished stage of a training. There is at most one per side; a later stage replaces it.
/// </summary>
/// <param name="trainingId">Together with the side the name of the model.</param>
/// <param name="side">The one that it has learned for.</param>
/// <param name="stage">The number of the stage that it was learned in last.</param>
/// <param name="inputVersion">The version of the input that it was trained with.</param>
/// <param name="onnx">The file. It was loaded and tried before it was saved.</param>
internal sealed class SavedModel(long trainingId, ActorSide side, int stage, int inputVersion, byte[] onnx)
{
    public long TrainingId { get; } = trainingId;

    public ActorSide Side { get; } = side;

    public int Stage { get; } = stage;

    public int InputVersion { get; } = inputVersion;

    public byte[] Onnx { get; } = onnx;
}
