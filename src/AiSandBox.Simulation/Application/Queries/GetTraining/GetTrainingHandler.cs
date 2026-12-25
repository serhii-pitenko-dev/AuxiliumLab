using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetTraining;

internal sealed class GetTrainingHandler(IGetTrainingReader reader, SeriesDatabase database) : IGetTraining
{
    public async Task<TrainingProgress> ExecuteAsync(long id, CancellationToken cancellationToken)
    {
        var training = await database.ReadAsync(token => reader.FindAsync(id, token), cancellationToken);
        return training?.ToProgress() ?? throw new TrainingNotFoundException(id);
    }
}
