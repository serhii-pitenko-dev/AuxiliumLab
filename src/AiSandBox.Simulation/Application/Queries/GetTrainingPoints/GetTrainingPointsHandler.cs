using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetTrainingPoints;

internal sealed class GetTrainingPointsHandler(IGetTrainingPointsReader reader, SeriesDatabase database) : IGetTrainingPoints
{
    public async Task<IReadOnlyList<TrainingPointFigures>> ExecuteAsync(
        long id, int after, CancellationToken cancellationToken) =>
        await database.ReadAsync(token => reader.FindPointsAsync(id, after, token), cancellationToken)
            ?? throw new TrainingNotFoundException(id);
}
