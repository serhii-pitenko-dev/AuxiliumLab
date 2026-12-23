using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.SavePreset;

internal sealed class SavePresetHandler(SeriesDatabase database) : ISavePreset
{
    public async Task<long> ExecuteAsync(string name, PresetSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(settings);
        var preset = await database.ChangeWithoutCoordinatorAsync(
            async (unitOfWork, token) =>
            {
                var added = (await unitOfWork.LockPresetsAsync(token)).Add(name, settings);
                unitOfWork.Add(added);
                return added;
            },
            cancellationToken);
        return preset.Id;
    }
}
