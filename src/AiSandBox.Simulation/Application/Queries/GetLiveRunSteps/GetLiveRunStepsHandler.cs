using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetLiveRunSteps;

internal sealed class GetLiveRunStepsHandler(LiveRunKeeper liveRuns) : IGetLiveRunSteps
{
    public StepPage Execute(Guid id, int from, int take) =>
        liveRuns.FindEpisode(id)?.GetSteps(from, take) ?? new StepPage([], Total: 0);
}
