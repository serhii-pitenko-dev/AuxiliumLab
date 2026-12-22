namespace AiSandBox.Simulation.Contracts;

public interface IResumeSeries
{
    /// <summary>Puts a stopped or interrupted series back into the queue. Given threads replace the kept number.</summary>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="SeriesStateException">The state of the series does not allow it.</exception>
    /// <exception cref="InvalidEpisodeSetupException">The number of threads is outside its limits.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long id, int? threads, CancellationToken cancellationToken);
}
