namespace AiSandBox.Simulation.Domain;

/// <summary>The model of the last finished stage of a training. There is one per training; a later stage replaces it.</summary>
/// <param name="trainingId">Also the id of the model.</param>
/// <param name="stage">The number of the stage that it was learned in last.</param>
/// <param name="inputVersion">The version of the input that it was trained with.</param>
/// <param name="onnx">The file. It was loaded and tried before it was saved.</param>
internal sealed class SavedModel(long trainingId, int stage, int inputVersion, byte[] onnx)
{
    public long TrainingId { get; } = trainingId;

    public int Stage { get; } = stage;

    public int InputVersion { get; } = inputVersion;

    public byte[] Onnx { get; } = onnx;
}
