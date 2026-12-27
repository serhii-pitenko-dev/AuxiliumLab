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
        LiveRunSettings settings,
        long seed,
        bool useRadiusOfModel,
        bool useRadiusOfEnemyModel,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ModelChoice.Check(settings.ActorBrain, settings.ModelId, settings.Enemies);

        // Without enemies their settings have no effect.
        var enemies = EnemyRules.HasEnemies(settings.Map, settings.EnemyAmount) ? settings.Enemies : new EnemySettings();
        var model = await FindAsync(
            ActorSide.Hero, settings.ModelId, useRadiusOfModel ? null : settings.VisionRadius, cancellationToken);
        var enemyModel = await FindAsync(
            ActorSide.Enemy, enemies.ModelId, useRadiusOfEnemyModel ? null : enemies.VisionRadius, cancellationToken);
        return liveRuns.Start(
            settings with
            {
                VisionRadius = model?.VisionRadius ?? settings.VisionRadius,
                Enemies = enemyModel is null
                    ? settings.Enemies
                    : enemies with { VisionRadius = enemyModel.Value.VisionRadius },
            },
            seed,
            model?.Model,
            enemyModel?.Model);
    }

    /// <summary>Null when the side plays without a model.</summary>
    private async Task<(LiveRunModel Model, int VisionRadius)?> FindAsync(
        ActorSide side, long? id, int? givenRadius, CancellationToken cancellationToken)
    {
        if (id is not { } modelId)
        {
            return null;
        }

        // Only here a live run needs the database. From now on it has the file.
        var model = await database.ReadAsync(
            token => models.FindModelToPlayAsync(modelId, side, token), cancellationToken);
        var radius = ModelChoice.GetVisionRadius(side, modelId, model?.VisionRadius, givenRadius);
        return (new LiveRunModel(model!.Name, () => modelLoader.LoadSaved(model.Saved, radius)), radius);
    }
}
