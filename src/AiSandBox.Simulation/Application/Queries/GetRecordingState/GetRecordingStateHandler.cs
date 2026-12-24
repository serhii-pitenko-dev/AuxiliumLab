using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetRecordingState;

internal sealed class GetRecordingStateHandler(RecordingKeeper recordings) : IGetRecordingState
{
    public async Task<ViewedState> ExecuteAsync(RecordingStep recordingStep, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recordingStep);
        var viewed = await recordings.GetAsync(recordingStep.SeriesId, recordingStep.Episode, cancellationToken);
        return viewed.FindStateAfter(recordingStep.Step)
            ?? throw new RecordingStepNotFoundException(recordingStep, viewed.Total);
    }
}
