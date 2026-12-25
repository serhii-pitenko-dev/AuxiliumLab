namespace AiSandBox.Simulation.Contracts;

public interface IRenameTraining
{
    /// <summary>Gives a training, and with it its model, another name, whatever its state is.</summary>
    /// <exception cref="InvalidEpisodeSetupException">The name is not valid.</exception>
    /// <exception cref="TrainingNotFoundException">There is no such training.</exception>
    /// <exception cref="TrainingNameTakenException">Another training has the name.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long id, string name, CancellationToken cancellationToken);
}
