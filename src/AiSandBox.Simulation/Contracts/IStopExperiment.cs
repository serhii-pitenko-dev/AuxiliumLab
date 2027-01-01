namespace AiSandBox.Simulation.Contracts;

public interface IStopExperiment
{
    /// <summary>
    /// Deletes the trainings of an experiment that wait or run, and keeps those that have ended, also one that ends by itself
    /// before it is ended. When none is left, the experiment is deleted too. Nothing of it starts any more. Does nothing when all
    /// have ended. Returns when it is done; after a loss it can be given again.
    /// </summary>
    /// <exception cref="ExperimentNotFoundException">There is no such experiment.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened, or a part of it, is unknown.</exception>
    Task ExecuteAsync(long id, CancellationToken cancellationToken);
}
