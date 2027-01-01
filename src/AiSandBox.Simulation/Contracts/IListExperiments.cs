namespace AiSandBox.Simulation.Contracts;

public interface IListExperiments
{
    /// <summary>The newest first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<ExperimentList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken);
}
