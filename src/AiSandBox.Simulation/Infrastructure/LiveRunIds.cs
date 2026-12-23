using AiSandBox.Simulation.Application.LiveRuns;

namespace AiSandBox.Simulation.Infrastructure;

internal sealed class LiveRunIds : ILiveRunIds
{
    public Guid Create() => Guid.NewGuid();
}
