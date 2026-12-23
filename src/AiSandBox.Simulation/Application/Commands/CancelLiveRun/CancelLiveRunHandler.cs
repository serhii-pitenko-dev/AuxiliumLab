using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.CancelLiveRun;

internal sealed class CancelLiveRunHandler(LiveRunKeeper liveRuns) : ICancelLiveRun
{
    public Task ExecuteAsync(Guid id, CancellationToken cancellationToken) => liveRuns.CancelAsync(id, cancellationToken);
}
