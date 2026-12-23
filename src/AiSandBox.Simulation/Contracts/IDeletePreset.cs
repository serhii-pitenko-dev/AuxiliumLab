namespace AiSandBox.Simulation.Contracts;

public interface IDeletePreset
{
    /// <summary>Deletes a preset. Does not need the worker.</summary>
    /// <exception cref="PresetNotFoundException">There is no such preset.</exception>
    /// <exception cref="LastPresetException">It is the only one.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(long id, CancellationToken cancellationToken);
}
