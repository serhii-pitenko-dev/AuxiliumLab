namespace AiSandBox.Simulation.Contracts;

public interface IGetRecordingSteps
{
    /// <summary>
    /// Returns those of the asked steps that exist. The recording that was read last is kept in memory, so it can be read on without the database.
    /// </summary>
    /// <param name="seriesId">Of the recording.</param>
    /// <param name="episode">The number of the episode.</param>
    /// <param name="range">Within its limits.</param>
    /// <param name="cancellationToken">Ends only the waiting.</param>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="InvalidEpisodeSetupException">
    /// <see cref="StepRange.Actor"/> is no actor of the episode.
    /// </exception>
    /// <exception cref="RecordingNotFoundException">The series has no recording of this episode.</exception>
    /// <exception cref="RecordingUnreadableException">The saved recording cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database is needed and cannot be used now.</exception>
    Task<StepPage> ExecuteAsync(long seriesId, int episode, StepRange range, CancellationToken cancellationToken);
}
