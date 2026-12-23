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
    public Task<StartedSeries> ExecuteAsync(StartSeriesCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        CheckSource(command);
        return coordinator.ExecuteAsync(
            async () =>
            {
                try
                {
                    return await FindOrCreateAsync(command);
                }
                catch (RequestKeyTakenException)
                {
                    // The commands come one after another, but the save of an earlier start that was given up can be
                    // committed after this one has looked. Now it is there.
                    return await FindOrCreateAsync(command);
                }
            },
            cancellationToken);
    }

    private async Task<StartedSeries> FindOrCreateAsync(StartSeriesCommand command)
    {
        var (series, isNew) = await database.ChangeAsync(async (unitOfWork, token) =>
        {
            // First of all: the source of the maps can be gone when the start is repeated.
            if (command.RequestKey is { } key && await unitOfWork.FindByRequestKeyAsync(key, token) is { } earlier)
            {
                return (earlier, false);
            }

            var readyMap = await GetReadyMapAsync(command, unitOfWork, token);
            var created = Series.Create(
                command.Settings,
                readyMap,
                command.Recording,
                command.Seed,
                command.Threads,
                processors,
                await unitOfWork.GetEndOfQueueAsync(token),
                timeProvider.GetUtcNow(),
                command.RequestKey);
            unitOfWork.Add(created);
            if (readyMap is not null)
            {
                unitOfWork.AddReadyMap(new SavedReadyMap(
                    created, RecordingFormat.ReadyMapVersion, RecordingFormat.WriteReadyMap(readyMap.State)));
            }

            return (created, true);
        });
        if (isNew)
        {
            logger.Accepted(series);
        }

        return new StartedSeries(series.Id, series.Seed, isNew);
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
