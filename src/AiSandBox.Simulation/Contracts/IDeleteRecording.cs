namespace AiSandBox.Simulation.Contracts;

public interface IDeleteRecording
{
    /// <summary>
    /// Deletes the recording of one episode and keeps its result. Its place can be filled again when the series is resumed.
    /// Returns when it is done.
    /// </summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="SeriesStateException">The series is running.</exception>
    /// <exception cref="RecordingNotFoundException">The series has no recording of this episode.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken);
}
