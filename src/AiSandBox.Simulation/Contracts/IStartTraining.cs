namespace AiSandBox.Simulation.Contracts;

public interface IStartTraining
{
    /// <summary>
    /// Puts a new training at the end of the queue, or returns the one that an earlier start with the same
    /// <see cref="StartTrainingCommand.RequestKey"/> has created. That one is found before anything else is checked.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting, a stage, the number of stages, the name or the length of the request key is not valid, or the model of
    /// the opponent cannot be chosen or has another vision radius.
    /// </exception>
    /// <exception cref="TrainerNotAvailableException">The trainer cannot be reached. A busy one is no obstacle.</exception>
    /// <exception cref="TrainingNameTakenException">Another training has the name.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<StartedTraining> ExecuteAsync(StartTrainingCommand command, CancellationToken cancellationToken);
}
