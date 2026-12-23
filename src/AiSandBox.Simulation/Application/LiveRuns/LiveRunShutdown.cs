using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.LiveRuns;

internal sealed class LiveRunShutdown(LiveRunKeeper liveRuns) : ILiveRunShutdown
{
    public Task ExecuteAsync(CancellationToken cancellationToken) => liveRuns.ShutDownAsync(cancellationToken);
}
