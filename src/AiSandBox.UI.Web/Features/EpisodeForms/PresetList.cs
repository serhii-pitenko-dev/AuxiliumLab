using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>The presets as a page knows them, for all its forms.</summary>
public sealed class PresetList
{
    private const string DefaultName = "Default";

    private bool hasFailed;

    /// <summary>By name.</summary>
    internal IReadOnlyList<PresetDto> Items { get; private set; } = [];

    /// <summary>They have been read. The forms work without them too.</summary>
    internal bool IsAvailable { get; private set; }

    /// <summary>Why no preset can be chosen, null when one can.</summary>
    internal string? Hint =>
        IsAvailable ? null
        : hasFailed ? "Presets are not available: the database cannot be used now."
        : "Reading the presets...";

    /// <summary>The preset with which a form starts, null when it was deleted or is not known.</summary>
    internal PresetDto? Default =>
        Items.FirstOrDefault(preset => string.Equals(preset.Name, DefaultName, StringComparison.OrdinalIgnoreCase));

    internal void Show(IReadOnlyList<PresetDto> presets)
    {
        Items = presets;
        IsAvailable = true;
    }

    internal void ReportFailure()
    {
        hasFailed = true;
        IsAvailable = false;
    }

    /// <summary>A preset that was saved now. It can be chosen before the list is read again.</summary>
    internal void Add(PresetDto preset) =>
        Items = [.. Items.Append(preset).OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)];

    /// <summary>The id of the preset whose deletion is on its way, from any form of the page.</summary>
    internal long? Deleting { get; set; }

    /// <summary>One after another, and the last preset stays.</summary>
    internal bool CanDelete => Deleting is null && Items.Count > 1;

    internal void Remove(PresetDto preset) => Items = [.. Items.Where(item => item.Id != preset.Id)];
}
