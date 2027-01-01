using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// All presets with the rules that concern more than one of them: unique names, the most presets and the last one. They
/// hold only when nobody else changes the presets until the change is saved.
/// </summary>
internal sealed class PresetList(IEnumerable<SavedPreset> saved)
{
    private readonly List<SavedPreset> presets = [.. saved];

    /// <summary>Returns the new preset.</summary>
    /// <exception cref="InvalidEpisodeSetupException">The name or a setting is not valid.</exception>
    /// <exception cref="PresetNameTakenException">Another preset has this name, whatever its case is.</exception>
    /// <exception cref="PresetLimitException">There is no place for another one.</exception>
    public SavedPreset Add(string name, PresetSettings settings)
    {
        UserGivenName.Check(
            name, nameof(Preset.Name), "preset", PresetLimits.MinNameLength, PresetLimits.MaxNameLength);
        var (map, amount) = EnemyRules.Calculate(settings.Map, settings.EnemyAmount);
        EpisodeSetupValidator.Validate(new EpisodeSetup
        {
            Seed = 0,
            Map = map,
            MaxTurns = settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = settings.ActorBrain,
            Enemies = settings.Enemies,
        });
        ModelChoice.Check(settings.ActorBrain, settings.ModelId, settings.Enemies);

        (map, var enemies) = EnemyRules.ToSaved(map, settings.Enemies);
        var added = new SavedPreset(name, settings with { Map = map, EnemyAmount = amount, Enemies = enemies });
        if (presets.Any(preset => preset.NormalizedName == added.NormalizedName))
        {
            throw new PresetNameTakenException();
        }

        if (presets.Count >= PresetLimits.MaxPresets)
        {
            throw new PresetLimitException();
        }

        presets.Add(added);
        return added;
    }

    /// <summary>Returns the removed preset.</summary>
    /// <exception cref="PresetNotFoundException">There is no such preset.</exception>
    /// <exception cref="LastPresetException">It is the only one.</exception>
    public SavedPreset Remove(long id)
    {
        var removed = presets.Find(preset => preset.Id == id) ?? throw new PresetNotFoundException(id);
        if (presets.Count <= PresetLimits.MinPresets)
        {
            throw new LastPresetException();
        }

        presets.Remove(removed);
        return removed;
    }

    /// <summary>The names of the presets in which a model of this training plays, in their order.</summary>
    public IReadOnlyList<string> GetNamesWithModel(long modelId) =>
    [
        .. presets.Where(preset => preset.Settings.ModelId == modelId || preset.Settings.Enemies.ModelId == modelId)
            .OrderBy(preset => preset.NormalizedName, StringComparer.Ordinal)
            .Select(preset => preset.Name),
    ];
}
