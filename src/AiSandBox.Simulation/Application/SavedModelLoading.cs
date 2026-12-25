using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application;

internal static class SavedModelLoading
{
    /// <param name="loader">Makes the model from its file.</param>
    /// <param name="saved">Null when the database does not have it.</param>
    /// <param name="visionRadius">The radius of the episodes, which is that of the training.</param>
    /// <exception cref="ModelUnreadableException">The model is missing or damaged, or does not fit.</exception>
    public static ITrainedModel LoadSaved(this ITrainedModelLoader loader, SavedModel? saved, int visionRadius) =>
        saved is null
            ? throw new ModelUnreadableException("it is missing")
            : loader.Load(new TrainedModelFile(saved.Onnx, visionRadius, saved.InputVersion));
}
