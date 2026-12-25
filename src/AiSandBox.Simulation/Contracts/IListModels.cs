namespace AiSandBox.Simulation.Contracts;

public interface IListModels
{
    /// <summary>All models that can be chosen as a brain, the newest first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<ModelSummary>> ExecuteAsync(CancellationToken cancellationToken);
}
