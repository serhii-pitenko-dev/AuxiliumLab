namespace AiSandBox.Simulation.Contracts;

public interface IGetRecording
{
    /// <summary>Returns the recording of one episode with all its steps.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="RecordingNotFoundException">The series has no recording of this episode.</exception>
    /// <exception cref="RecordingUnreadableException">The saved recording cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<Recording> ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken);
}
