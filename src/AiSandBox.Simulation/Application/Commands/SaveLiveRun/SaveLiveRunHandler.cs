using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.SaveLiveRun;

internal sealed class SaveLiveRunHandler(
    LiveRunKeeper liveRuns,
    IStartSeries startSeries,
    ILogger<SaveLiveRunHandler> logger) : ISaveLiveRun
{
    /// <summary>With a colon, which the key of a request to Host cannot have.</summary>
    private const string RequestKeyPrefix = "live:";

    public async Task<StartedSeries> ExecuteAsync(Guid id, CancellationToken cancellationToken)
    {
        // First of all: from now on the live run can be replaced.
        var (settings, seed) = liveRuns.GetCompleted(id);
        using var scope = logger.BeginLiveRun(id);
        var started = await startSeries.ExecuteAsync(
            new StartSeriesCommand(
                new SeriesSettings
                {
                    Episodes = 1,
                    Map = settings.Map,
                    MaxTurns = settings.MaxTurns,
                    ActorSpeed = settings.ActorSpeed,
                    ActorBrain = settings.ActorBrain,
                },
                seed,
                Threads: null,
                new RecordingSettings { Maximum = 1 },
                RequestKey: $"{RequestKeyPrefix}{id}"),
            cancellationToken);
        if (started.Created)
        {
            logger.LiveRunSaved(id, started.Id);
        }

        return started;
    }
}
