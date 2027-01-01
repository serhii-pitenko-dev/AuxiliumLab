namespace AiSandBox.Simulation.Contracts;

public interface IListTrainingIds
{
    /// <summary>Returns all trainings, as they are at one moment, the highest id first.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<ListedTraining>> ExecuteAsync(CancellationToken cancellationToken);
}
