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
        CheckName(name);
        EpisodeSetupValidator.Validate(new EpisodeSetup
        {
            Seed = 0,
            Map = settings.Map,
            MaxTurns = settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = settings.ActorBrain,
        });

        var added = new SavedPreset(name, settings);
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

    private static void CheckName(string name)
    {
        if (name.Length is < PresetLimits.MinNameLength or > PresetLimits.MaxNameLength)
        {
            throw InvalidName(
                $"has {name.Length} characters, but must have from {PresetLimits.MinNameLength} to {PresetLimits.MaxNameLength}");
        }

        if (char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1]))
        {
            throw InvalidName("has a space at one of its ends");
        }

        // PostgreSQL has no text with it, and its refusal would look like a lost database.
        if (name.Contains('\0', StringComparison.Ordinal))
        {
            throw InvalidName("has a character with the code 0");
        }
    }

    private static InvalidEpisodeSetupException InvalidName(string problem) =>
        new(nameof(Preset.Name), $"The name of the preset {problem}.");
}
