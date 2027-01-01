using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetRecording;

internal sealed class GetRecordingHandler(IGetRecordingReader reader, SeriesDatabase database) : IGetRecording
{
    public async Task<Recording> ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken)
    {
        var lookup = await database.ReadAsync(
            token => reader.FindRecordingAsync(seriesId, episode, token), cancellationToken)
            ?? throw new SeriesNotFoundException(seriesId);
        var found = lookup.Found ?? throw new RecordingNotFoundException(seriesId, episode);
        var recorded = RecordingFormat.ReadRecording(found.Body.FormatVersion, found.Body.Json);
        return new Recording(
            found.Summary,
            found.VisionRadius,
            found.EnemyVisionRadius,
            found.ActorBrain,
            found.EnemyBrain,
            recorded.InitialState,
            recorded.Steps);
    }
}
