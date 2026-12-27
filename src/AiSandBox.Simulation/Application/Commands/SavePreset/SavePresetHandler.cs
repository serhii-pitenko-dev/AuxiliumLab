using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Commands.SavePreset;

internal sealed class SavePresetHandler(SeriesDatabase database) : ISavePreset
{
    public async Task<AddedPreset> ExecuteAsync(
        string name,
        PresetSettings settings,
        bool useRadiusOfModel,
        bool useRadiusOfEnemyModel,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(settings);
        ModelChoice.Check(settings.ActorBrain, settings.ModelId, settings.Enemies);
        var (preset, models) = await database.ChangeWithoutCoordinatorAsync(
            async (unitOfWork, token) =>
            {
                var presets = await unitOfWork.LockPresetsAsync(token);

                // After the lock, which a deletion of a model takes too: it sees this preset, or its model is gone here. Without
                // enemies their settings have no effect.
                var enemies = EnemyRules.HasEnemies(settings.Map, settings.EnemyAmount)
                    ? settings.Enemies
                    : new EnemySettings();
                var used = await ModelsToUse.FindAsync(unitOfWork, settings.ModelId, enemies.ModelId, token);
                var added = presets.Add(name, settings with
                {
                    VisionRadius = used.GetRadiusOfHero(settings.ModelId, settings.VisionRadius, useRadiusOfModel),
                    Enemies = used.AddRadiusTo(enemies, useRadiusOfEnemyModel),
                });
                unitOfWork.Add(added);
                return (added, used);
            },
            cancellationToken);
        return new AddedPreset(preset.Id, preset.Settings, models.OfHero?.Name, models.OfEnemies?.Name);
    }
}
