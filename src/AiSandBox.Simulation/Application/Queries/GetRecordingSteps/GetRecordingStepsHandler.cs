using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetRecordingSteps;

internal sealed class GetRecordingStepsHandler(RecordingKeeper recordings) : IGetRecordingSteps
{
    public async Task<StepPage> ExecuteAsync(
        long seriesId, int episode, int from, int take, CancellationToken cancellationToken) =>
        (await recordings.GetAsync(seriesId, episode, cancellationToken)).GetSteps(from, take);
}
