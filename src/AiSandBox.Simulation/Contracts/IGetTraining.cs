namespace AiSandBox.Simulation.Contracts;

public interface IGetTraining
{
    /// <summary>The training as it was saved last.</summary>
    /// <exception cref="TrainingNotFoundException">There is no such training.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<TrainingProgress> ExecuteAsync(long id, CancellationToken cancellationToken);
}
