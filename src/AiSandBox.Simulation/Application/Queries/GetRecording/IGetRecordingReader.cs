using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetRecording;

internal interface IGetRecordingReader
{
    /// <summary>Null when there is no such series.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<RecordingLookup?> FindRecordingAsync(long seriesId, int episode, CancellationToken cancellationToken);
}

/// <summary>What an existing series has for an episode.</summary>
/// <param name="Found">Null when there is no recording of it.</param>
internal sealed record RecordingLookup(FoundRecording? Found);

/// <param name="VisionRadius">Of the series, read together with the recording.</param>
internal sealed record FoundRecording(RecordingSummary Summary, int VisionRadius, SavedBody Body);
