namespace AiSandBox.Simulation.Contracts;

public interface ISavePreset
{
    /// <summary>Saves the settings under a new name and returns the id of the preset. Does not need the worker.</summary>
    /// <param name="name">Saved as it is. Unique, ignoring case.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// The name or a setting is outside its limits, or the name has spaces at its ends.
    /// </exception>
    /// <exception cref="PresetNameTakenException">There is a preset with this name.</exception>
    /// <exception cref="PresetLimitException">There are already <see cref="PresetLimits.MaxPresets"/>.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<long> ExecuteAsync(string name, PresetSettings settings, CancellationToken cancellationToken);
}
