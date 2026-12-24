using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Commands.SavePreset;

internal sealed class SavePresetHandler(SeriesDatabase database) : ISavePreset
{
    public async Task<AddedPreset> ExecuteAsync(
        string name, PresetSettings settings, bool useRadiusOfModel, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(settings);
        ModelChoice.Check(settings.ActorBrain, settings.ModelId);
        var (preset, modelName) = await database.ChangeWithoutCoordinatorAsync(
            async (unitOfWork, token) =>
            {
                var presets = await unitOfWork.LockPresetsAsync(token);

                // After the lock, which a deletion of the model takes too: it sees this preset, or its model is gone here.
                var model = settings.ModelId is { } id ? await unitOfWork.FindModelToUseAsync(id, token) : null;
                var added = presets.Add(
                    name,
                    settings.ModelId is { } modelId
                        ? settings with
                        {
                            VisionRadius = ModelChoice.GetVisionRadius(
                                modelId, model?.ModelRadius, useRadiusOfModel ? null : settings.VisionRadius),
                        }
                        : settings);
                unitOfWork.Add(added);
                return (added, model?.Name);
            },
            cancellationToken);
        return new AddedPreset(preset.Id, preset.Settings.VisionRadius, modelName);
    }
}
