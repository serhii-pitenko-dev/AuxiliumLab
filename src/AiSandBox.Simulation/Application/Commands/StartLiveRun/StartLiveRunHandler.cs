using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.StartLiveRun;

internal sealed class StartLiveRunHandler(LiveRunKeeper liveRuns) : IStartLiveRun
{
    public Guid Execute(LiveRunSettings settings, long seed)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return liveRuns.Start(settings, seed);
    }
}
