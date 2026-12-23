using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.DeletePreset;

internal sealed class DeletePresetHandler(SeriesDatabase database) : IDeletePreset
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        database.ChangeWithoutCoordinatorAsync(
            async (unitOfWork, token) =>
            {
                var removed = (await unitOfWork.LockPresetsAsync(token)).Remove(id);
                unitOfWork.Remove(removed);
                return removed;
            },
            cancellationToken);
}
