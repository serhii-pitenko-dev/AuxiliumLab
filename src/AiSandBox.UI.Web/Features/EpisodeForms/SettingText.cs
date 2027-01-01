namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>What a setting is called and what it does. All of them are in <see cref="SettingTexts"/>.</summary>
/// <param name="Label">The full one: the beginning of the tooltip and the name for screen readers.</param>
/// <param name="Explanation">What it does, and what a larger or smaller value changes.</param>
public sealed record SettingText(string Label, string Explanation)
{
    private readonly string? shortLabel;
    private readonly string? rowLabel;

    /// <summary>What a compact field shows when the full label is too long.</summary>
    public string ShortLabel { get => shortLabel ?? Label; init => shortLabel = value; }

    /// <summary>The same for a label that stands to the left of its field. Empty: the field before it has the label of both.</summary>
    public string RowLabel { get => rowLabel ?? ShortLabel; init => rowLabel = value; }
}
