using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

internal sealed class ModelInputs : IModelInputs
{
    public int Version => ModelInput.Version;

    public int GetSize(int visionRadius) => ModelInput.GetSize(visionRadius);

    public IModelInput StartEpisode(int visionRadius, int actorSpeed) => new ModelInput(visionRadius, actorSpeed);
}
