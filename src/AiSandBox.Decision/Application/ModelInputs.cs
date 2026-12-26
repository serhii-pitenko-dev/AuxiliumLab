using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Application;

internal sealed class ModelInputs : IModelInputs
{
    public int GetSize(int version, int visionRadius) => ModelInput.GetSize(version, visionRadius);

    public IModelInput StartEpisode(int version, ActorSide side, int visionRadius, int actorSpeed) =>
        new ModelInput(version, side, visionRadius, actorSpeed);
}
