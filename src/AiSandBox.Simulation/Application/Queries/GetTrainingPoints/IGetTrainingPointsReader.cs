using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetTrainingPoints;

internal interface IGetTrainingPointsReader
{
    /// <summary>The points with a higher number, in their order. Null when there is no such training.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<TrainingPointFigures>?> FindPointsAsync(long trainingId, int after, CancellationToken cancellationToken);
}
