namespace AiSandBox.Simulation.Contracts;

public interface IListPresets
{
    /// <summary>Returns all presets by name.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now.</exception>
    Task<IReadOnlyList<Preset>> ExecuteAsync(CancellationToken cancellationToken);
}
