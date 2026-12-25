namespace AiSandBox.Simulation.Contracts;

public interface IStartSeries
{
    /// <summary>
    /// Puts a new series at the end of the queue, or returns the one that an earlier start with the same
    /// <see cref="StartSeriesCommand.RequestKey"/> has created.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting, the number of threads or the length of the request key is outside its limits, there is not exactly one
    /// source of the maps, no episode can start from the given state, or the model cannot be chosen or has another vision
    /// radius.
    /// </exception>
    /// <exception cref="SeriesNotFoundException">There is no series to start from.</exception>
    /// <exception cref="RecordingNotFoundException">There is no recording to start from.</exception>
    /// <exception cref="RecordingStepNotFoundException">The recording to start from has fewer steps.</exception>
    /// <exception cref="RecordingUnreadableException">The recording to start from cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<StartedSeries> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken);
}
