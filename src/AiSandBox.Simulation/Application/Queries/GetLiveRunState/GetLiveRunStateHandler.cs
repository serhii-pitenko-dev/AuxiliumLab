using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetLiveRunState;

internal sealed class GetLiveRunStateHandler(LiveRunKeeper liveRuns) : IGetLiveRunState
{
    public ViewedState Execute(Guid id, int stepNumber) =>
        liveRuns.FindEpisode(id)?.FindStateAfter(stepNumber) ?? throw new StepNotPlayedException(id, stepNumber);
}
