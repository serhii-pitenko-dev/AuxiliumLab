using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.RenameTraining;

internal sealed class RenameTrainingHandler(
    QueueCoordinator coordinator,
    SeriesDatabase database,
    ILogger<RenameTrainingHandler> logger) : IRenameTraining
{
    public Task ExecuteAsync(long id, string name, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        return coordinator.ExecuteAsync(
            async () =>
            {
                var (training, earlierName) = await coordinator.ChangeTrainingAsync(
                    id,
                    () => database.ChangeAsync(async (unitOfWork, token) =>
                    {
                        var found = await unitOfWork.FindTrainingAsync(id, token) ?? throw new TrainingNotFoundException(id);
                        var before = found.Name;
                        found.Rename(name);
                        return await unitOfWork.IsNameTakenAsync(found, token)
                            ? throw new TrainingNameTakenException()
                            : (found, before);
                    }));
                logger.Renamed(training, earlierName);
            },
            cancellationToken);
    }
}
