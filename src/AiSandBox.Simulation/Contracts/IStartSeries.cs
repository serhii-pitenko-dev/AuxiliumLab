namespace AiSandBox.Simulation.Contracts;

public interface IStartSeries
{
    /// <summary>Puts a new series at the end of the queue and returns its id.</summary>
    /// <exception cref="InvalidEpisodeSetupException">A setting or the number of threads is outside its limits.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<long> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken);
}
