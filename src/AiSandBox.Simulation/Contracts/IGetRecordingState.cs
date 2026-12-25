namespace AiSandBox.Simulation.Contracts;

public interface IGetRecordingState
{
    /// <summary>
    /// Returns the map as it was after a step, with what the actor sees. The recording is kept in memory as for <see cref="IGetRecordingSteps"/>.
    /// </summary>
    /// <param name="recordingStep">Its <see cref="RecordingStep.Step"/> is at least 0.</param>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="RecordingNotFoundException">The series has no recording of this episode.</exception>
    /// <exception cref="RecordingStepNotFoundException">The recording has fewer steps.</exception>
    /// <exception cref="RecordingUnreadableException">The saved recording cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database is needed and cannot be used now.</exception>
    Task<ViewedState> ExecuteAsync(RecordingStep recordingStep, CancellationToken cancellationToken);
}
