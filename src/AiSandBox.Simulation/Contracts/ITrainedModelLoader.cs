namespace AiSandBox.Simulation.Contracts;

public interface ITrainedModelLoader
{
    /// <exception cref="ModelUnreadableException">
    /// The file is damaged, has other inputs or outputs than expected or an unknown version of the input, or gives numbers
    /// that are not finite.
    /// </exception>
    ITrainedModel Load(TrainedModelFile file);
}
