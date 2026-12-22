namespace AiSandBox.Simulation.Contracts;

public interface IStartSeries
{
    /// <summary>Puts a new series at the end of the queue and returns its id.</summary>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting or the number of threads is outside its limits, there is not exactly one source of the maps, or no episode
    /// can start from the given state.
    /// </exception>
    /// <exception cref="SeriesNotFoundException">There is no series to start from.</exception>
    /// <exception cref="RecordingNotFoundException">There is no recording to start from.</exception>
    /// <exception cref="RecordingStepNotFoundException">The recording to start from has fewer steps.</exception>
    /// <exception cref="RecordingUnreadableException">The recording to start from cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<long> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken);
}
