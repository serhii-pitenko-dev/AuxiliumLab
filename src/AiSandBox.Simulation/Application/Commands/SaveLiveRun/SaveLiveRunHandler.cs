using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Commands.SaveLiveRun;

internal sealed class SaveLiveRunHandler(
    LiveRunKeeper liveRuns,
    IStartSeries startSeries,
    ILogger<SaveLiveRunHandler> logger) : ISaveLiveRun
{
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
                    EnemyAmount = settings.EnemyAmount,
                    MaxTurns = settings.MaxTurns,
                    ActorSpeed = settings.ActorSpeed,
                    VisionRadius = settings.VisionRadius,
                    ActorBrain = settings.ActorBrain,
                    ModelId = settings.ModelId,
                    Enemies = settings.Enemies,
                },
                seed,
                Threads: null,
                // The live run has them too.
                new RecordingSettings { Maximum = 1, WithProbabilities = true },
                RequestKey: LiveRunRequestKey.Create(id)),
            cancellationToken);
        if (started.Created)
        {
            logger.LiveRunSaved(id, started.Id);
        }

        return started;
    }
}
