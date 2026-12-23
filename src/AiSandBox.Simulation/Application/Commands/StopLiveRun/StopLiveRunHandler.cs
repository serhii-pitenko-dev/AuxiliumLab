using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.StopLiveRun;

internal sealed class StopLiveRunHandler(LiveRunKeeper liveRuns) : IStopLiveRun
{
    public Task ExecuteAsync(Guid id, CancellationToken cancellationToken) => liveRuns.StopAsync(id, cancellationToken);
}
