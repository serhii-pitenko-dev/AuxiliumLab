using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetLiveRun;

internal sealed class GetLiveRunHandler(LiveRunKeeper liveRuns) : IGetLiveRun
{
    public LiveRun Execute(Guid id) => liveRuns.Get(id);

    public LiveRun? ExecuteForCurrent() => liveRuns.FindCurrent();
}
