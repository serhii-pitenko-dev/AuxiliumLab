namespace AiSandBox.Simulation.Contracts;

public interface IStartExperiment
{
    /// <summary>
    /// Creates an experiment and puts all its trainings at the end of the queue, one behind the other, or does nothing at all.
    /// Returns the one that an earlier start with the same <see cref="StartExperimentCommand.RequestKey"/> has created, whatever
    /// has happened to its trainings since. That one is looked for before every refusal.
    /// </summary>
    /// <exception cref="InvalidExperimentException">
    /// The number of the variants or what varies is not valid, or a variant is not valid as a training with these stages, also when
    /// a model cannot be chosen.
    /// </exception>
    /// <exception cref="InvalidEpisodeSetupException">The name or the length of the request key is not valid.</exception>
    /// <exception cref="TrainerNotAvailableException">The trainer cannot be reached. A busy one is no obstacle.</exception>
    /// <exception cref="ExperimentNameTakenException">
    /// Another experiment has the name, or a training has the name of one of the variants.
    /// </exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<StartedExperiment> ExecuteAsync(StartExperimentCommand command, CancellationToken cancellationToken);
}
