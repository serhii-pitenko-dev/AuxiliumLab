namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// A loaded model, made by <see cref="ITrainedModelLoader"/>. Episodes in parallel can share it. Who has loaded it disposes
/// it after the last episode that plays with it.
/// </summary>
public interface ITrainedModel : IDisposable
{
    /// <summary>The radius it was trained with, the only one it can play with.</summary>
    int VisionRadius { get; }
}
