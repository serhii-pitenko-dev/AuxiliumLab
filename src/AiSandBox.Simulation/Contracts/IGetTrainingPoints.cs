namespace AiSandBox.Simulation.Contracts;

public interface IGetTrainingPoints
{
    /// <summary>
    /// The saved points of a training with a higher number than the given one, in their order. Empty when there are none, also
    /// for a training of before there were points.
    /// </summary>
    /// <param name="id">Of the training.</param>
    /// <param name="after">The last known number. 0: all points.</param>
    /// <param name="cancellationToken">Ends the query.</param>
    /// <exception cref="TrainingNotFoundException">There is no such training.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<TrainingPointFigures>> ExecuteAsync(long id, int after, CancellationToken cancellationToken);
}
