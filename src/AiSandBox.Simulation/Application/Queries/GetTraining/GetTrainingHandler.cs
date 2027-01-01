using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetTraining;

internal sealed class GetTrainingHandler(
    IGetTrainingReader reader, SeriesDatabase database, RunningTimeLeft timeLeft) : IGetTraining
{
    public async Task<TrainingProgress> ExecuteAsync(long id, CancellationToken cancellationToken)
    {
        var training = await database.ReadAsync(token => reader.FindAsync(id, token), cancellationToken);
        return training?.ToProgress(timeLeft.Find(training)) ?? throw new TrainingNotFoundException(id);
    }
}
