namespace AiSandBox.Simulation.Contracts;

public interface IGetRecordingSteps
{
    /// <summary>
    /// Returns those of the steps <paramref name="from"/> to <paramref name="from"/> + <paramref name="take"/> - 1 that
    /// exist. The recording that was read last is kept in memory, so it can be read on without the database.
    /// </summary>
    /// <param name="from">At least 1.</param>
    /// <param name="take">At least 1.</param>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="RecordingNotFoundException">The series has no recording of this episode.</exception>
    /// <exception cref="RecordingUnreadableException">The saved recording cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database is needed and cannot be used now.</exception>
    Task<StepPage> ExecuteAsync(long seriesId, int episode, int from, int take, CancellationToken cancellationToken);
}
