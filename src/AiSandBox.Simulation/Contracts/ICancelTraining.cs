namespace AiSandBox.Simulation.Contracts;

public interface ICancelTraining
{
    /// <summary>
    /// Deletes a training with all its data and its models, whatever its state is. A running one is ended first. Returns when it
    /// is done.
    /// </summary>
    /// <exception cref="TrainingNotFoundException">There is no such training.</exception>
    /// <exception cref="ModelInUseException">
    /// A preset, a series that has not ended or a training that waits or runs uses its model. Nothing was changed.
    /// </exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long id, CancellationToken cancellationToken);
}
