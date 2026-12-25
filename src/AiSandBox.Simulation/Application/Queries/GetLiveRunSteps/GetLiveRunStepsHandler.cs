using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetLiveRunSteps;

internal sealed class GetLiveRunStepsHandler(LiveRunKeeper liveRuns) : IGetLiveRunSteps
{
    public StepPage Execute(Guid id, StepRange range) =>
        liveRuns.FindEpisode(id)?.GetSteps(range) ?? new StepPage([], Total: 0);
}
