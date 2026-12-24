using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Commands.StartLiveRun;

internal sealed class StartLiveRunHandler(
    LiveRunKeeper liveRuns,
    SeriesDatabase database,
    IModelToPlayReader models,
    ITrainedModelLoader modelLoader) : IStartLiveRun
{
    public async Task<Guid> ExecuteAsync(
        LiveRunSettings settings, long seed, bool useRadiusOfModel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ModelChoice.Check(settings.ActorBrain, settings.ModelId);
        if (settings.ModelId is not { } modelId)
        {
            return liveRuns.Start(settings, seed);
        }

        // Only here a live run needs the database. From now on it has the file.
        var model = await database.ReadAsync(token => models.FindModelToPlayAsync(modelId, token), cancellationToken);
        var radius = ModelChoice.GetVisionRadius(
            modelId, model?.VisionRadius, useRadiusOfModel ? null : settings.VisionRadius);
        return liveRuns.Start(
            settings with { VisionRadius = radius },
            seed,
            new LiveRunModel(model!.Name, () => modelLoader.LoadSaved(model.Saved, radius)));
    }
}
