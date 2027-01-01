namespace AiSandBox.Simulation.Contracts;

public interface IGetExperiment
{
    /// <summary>The experiment and its trainings as they were saved last, all from the same moment.</summary>
    /// <exception cref="ExperimentNotFoundException">There is no such experiment.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<ExperimentProgress> ExecuteAsync(long id, CancellationToken cancellationToken);
}
