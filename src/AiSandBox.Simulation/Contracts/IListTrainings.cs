namespace AiSandBox.Simulation.Contracts;

public interface IListTrainings
{
    /// <summary>The newest first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<TrainingList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken);
}
