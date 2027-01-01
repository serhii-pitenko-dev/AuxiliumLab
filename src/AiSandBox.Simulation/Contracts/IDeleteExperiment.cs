namespace AiSandBox.Simulation.Contracts;

public interface IDeleteExperiment
{
    /// <summary>
    /// Deletes an experiment with all its trainings, their data and models, whatever their states are. A running one is ended after
    /// the others were deleted. Returns when it is done; after a loss it can be given again.
    /// </summary>
    /// <exception cref="ExperimentNotFoundException">There is no such experiment.</exception>
    /// <exception cref="ExperimentInUseException">
    /// A preset, a series that has not ended or a training that waits or runs uses a model of it. Nothing was changed, and a running
    /// training goes on.
    /// </exception>
    /// <exception cref="ExperimentPartlyDeletedException">
    /// The running training has ended by itself and its model was taken into use before it was deleted. It is the only one left.
    /// </exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened, or a part of it, is unknown.</exception>
    Task ExecuteAsync(long id, CancellationToken cancellationToken);
}
