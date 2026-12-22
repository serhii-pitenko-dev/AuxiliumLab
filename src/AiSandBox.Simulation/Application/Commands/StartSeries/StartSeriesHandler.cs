using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.StartSeries;

internal sealed class StartSeriesHandler(
    SeriesCoordinator coordinator,
    SeriesDatabase database,
    ProcessorCount processors,
    TimeProvider timeProvider,
    ILogger<StartSeriesHandler> logger) : IStartSeries
{
    public Task<long> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return coordinator.ExecuteAsync(
            async () =>
            {
                var series = await database.ChangeAsync(async (unitOfWork, token) =>
                {
                    var created = Series.Create(
                        command.Settings,
                        readyMap: null,
                        command.Recording,
                        command.Seed,
                        command.Threads,
                        processors,
                        await unitOfWork.GetEndOfQueueAsync(token),
                        timeProvider.GetUtcNow());
                    unitOfWork.Add(created);
                    return created;
                });
                logger.Accepted(series);
                return series.Id;
            },
            cancellationToken);
    }
}
