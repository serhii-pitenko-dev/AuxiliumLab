using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>A preset as it is saved. Created and checked by <see cref="PresetList"/>; it never changes.</summary>
internal sealed class SavedPreset
{
    public SavedPreset(string name, PresetSettings settings)
    {
        Name = name;
        NormalizedName = Normalize(name);
        Settings = settings;
    }

    /// <summary>For EF Core.</summary>
    private SavedPreset()
    {
    }

    /// <summary>Given by the database when the preset is saved.</summary>
    public long Id { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Equal for names that differ only in case.</summary>
    public string NormalizedName { get; private set; } = null!;

    public PresetSettings Settings { get; private set; } = null!;

    /// <summary>Keeps the length: every character is replaced by one.</summary>
    public static string Normalize(string name) => name.ToUpperInvariant();
}
