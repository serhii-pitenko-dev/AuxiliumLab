using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetRecordingSteps;

internal sealed class GetRecordingStepsHandler(RecordingKeeper recordings) : IGetRecordingSteps
{
    public async Task<StepPage> ExecuteAsync(
        long seriesId, int episode, StepRange range, CancellationToken cancellationToken) =>
        (await recordings.GetAsync(seriesId, episode, cancellationToken)).GetSteps(range);
}
