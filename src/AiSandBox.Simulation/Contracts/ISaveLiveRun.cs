namespace AiSandBox.Simulation.Contracts;

public interface ISaveLiveRun
{
    /// <summary>
    /// Starts a series of one episode with the settings and the seed of a completed live run, which records it. As long as
    /// this series exists, saving again returns it.
    /// </summary>
    /// <exception cref="LiveRunNotFoundException">There is no such live run.</exception>
    /// <exception cref="LiveRunStateException">It is not completed.</exception>
    /// <exception cref="ModelDeletedException">Its model is deleted, and no series was saved from it before.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<StartedSeries> ExecuteAsync(Guid id, CancellationToken cancellationToken);
}
