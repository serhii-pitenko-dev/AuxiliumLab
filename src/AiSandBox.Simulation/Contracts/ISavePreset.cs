namespace AiSandBox.Simulation.Contracts;

public interface ISavePreset
{
    /// <summary>Saves the settings under a new name and returns the preset. Does not need the worker.</summary>
    /// <param name="name">Saved as it is. Unique, ignoring case.</param>
    /// <param name="settings">Of the preset.</param>
    /// <param name="useRadiusOfModel">
    /// With a trained model: no vision radius was asked for, so <see cref="PresetSettings.VisionRadius"/> is replaced.
    /// </param>
    /// <param name="useRadiusOfEnemyModel">The same for the enemies.</param>
    /// <param name="cancellationToken">Ends only the waiting.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// The name or a setting is outside its limits, the name has spaces at its ends, or the model cannot be chosen or has
    /// another vision radius.
    /// </exception>
    /// <exception cref="PresetNameTakenException">There is a preset with this name.</exception>
    /// <exception cref="PresetLimitException">There are already <see cref="PresetLimits.MaxPresets"/>.</exception>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task<AddedPreset> ExecuteAsync(
        string name,
        PresetSettings settings,
        bool useRadiusOfModel,
        bool useRadiusOfEnemyModel,
        CancellationToken cancellationToken);
}
