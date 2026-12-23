using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListPresets;

internal sealed class ListPresetsHandler(IListPresetsReader reader, SeriesDatabase database) : IListPresets
{
    public Task<IReadOnlyList<Preset>> ExecuteAsync(CancellationToken cancellationToken) =>
        database.ReadAsync(reader.ListPresetsAsync, cancellationToken);
}
