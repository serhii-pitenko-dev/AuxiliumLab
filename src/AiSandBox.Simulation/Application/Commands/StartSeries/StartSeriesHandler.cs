using AiSandBox.Simulation.Application.Recordings;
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
        CheckSource(command);
        return coordinator.ExecuteAsync(
            async () =>
            {
                var series = await database.ChangeAsync(async (unitOfWork, token) =>
                {
                    var readyMap = await GetReadyMapAsync(command, unitOfWork, token);
                    var created = Series.Create(
                        command.Settings,
                        readyMap,
                        command.Recording,
                        command.Seed,
                        command.Threads,
                        processors,
                        await unitOfWork.GetEndOfQueueAsync(token),
                        timeProvider.GetUtcNow());
                    unitOfWork.Add(created);
                    if (readyMap is not null)
                    {
                        unitOfWork.AddReadyMap(new SavedReadyMap(
                            created, RecordingFormat.ReadyMapVersion, RecordingFormat.WriteReadyMap(readyMap.State)));
                    }

                    return created;
                });
                logger.Accepted(series);
                return series.Id;
            },
            cancellationToken);
    }

    private static void CheckSource(StartSeriesCommand command)
    {
        object?[] sources = [command.Settings.Map, command.StartFrom, command.Map];
        var given = sources.Count(source => source is not null);
        if (given != 1)
        {
            throw new InvalidEpisodeSetupException(
                nameof(StartSeriesCommand.Map),
                $"Exactly one source of the maps must be given (settings of generated maps, StartFrom or Map), but there are {given}.");
        }

        if (command.StartFrom is { Step: < 0 } from)
        {
            throw new InvalidEpisodeSetupException(
                nameof(StartSeriesCommand.StartFrom), $"The step of StartFrom is {from.Step}, but must be at least 0.");
        }
    }

    /// <summary>Null when every episode generates its own map.</summary>
    private static async Task<ReadyMap?> GetReadyMapAsync(
        StartSeriesCommand command,
        ISeriesUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (command.StartFrom is not { } from)
        {
            return command.Map is null ? null : ReadyMap.Create(command.Map, from: null);
        }

        _ = await unitOfWork.FindAsync(from.SeriesId, cancellationToken) ?? throw new SeriesNotFoundException(from.SeriesId);
        var saved = await unitOfWork.FindRecordingAsync(from.SeriesId, from.Episode, cancellationToken)
            ?? throw new RecordingNotFoundException(from.SeriesId, from.Episode);
        var recorded = RecordingFormat.ReadRecording(saved.FormatVersion, saved.Body);
        if (from.Step > recorded.Steps.Count)
        {
            throw new RecordingStepNotFoundException(from, recorded.Steps.Count);
        }

        return ReadyMap.Create(recorded.GetStateAfter(from.Step), from);
    }
}
