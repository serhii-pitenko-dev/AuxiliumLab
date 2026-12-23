using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListPresets;

internal interface IListPresetsReader
{
    /// <summary>By name, without case.</summary>
    /// <exception cref="DatabaseLostException">The database failed.</exception>
    Task<IReadOnlyList<Preset>> ListPresetsAsync(CancellationToken cancellationToken);
}
