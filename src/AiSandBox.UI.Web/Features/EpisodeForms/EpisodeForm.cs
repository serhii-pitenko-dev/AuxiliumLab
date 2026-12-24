using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>The state of one <see cref="EpisodeSettingsFields"/>. It begins with the defaults of Host.</summary>
public sealed class EpisodeForm
{
    private PresetDto? chosen;

    internal EpisodeForm(OptionsDto options)
    {
        Options = options;
        Settings = EpisodeSettings.From(options);
    }

    internal OptionsDto Options { get; }

    /// <summary>The current values of the fields. Another object after a preset has filled them.</summary>
    internal EpisodeSettings Settings { get; private set; }

    /// <summary>
    /// The chosen preset for as long as the fields have its values, so that it can be chosen again after a change.
    /// </summary>
    internal PresetDto? Preset => chosen is not null && Settings == EpisodeSettings.From(chosen) ? chosen : null;

    /// <summary>The last request with these settings, if it was refused.</summary>
    internal Refusal? Refusal { get; set; }

    internal void Fill(PresetDto preset)
    {
        chosen = preset;
        Settings = EpisodeSettings.From(preset);
    }

    /// <summary>Fills the form unless the user has already chosen a preset or changed a field.</summary>
    internal void StartWith(PresetDto preset)
    {
        if (chosen is null && Settings == EpisodeSettings.From(Options))
        {
            Fill(preset);
        }
    }

    internal EpisodeForm Copy() => new(Options) { chosen = chosen, Settings = Settings with { } };

    internal SavePresetDto ToPreset(string? name) => new()
    {
        Name = name,
        Width = Settings.Width,
        Height = Settings.Height,
        BlockSharePercent = Settings.BlockSharePercent,
        MaxTurns = Settings.MaxTurns,
        ActorSpeed = Settings.ActorSpeed,
        VisionRadius = Settings.VisionRadius,
        Brain = Settings.Brain,
    };

    internal string? GetBrainError(string? brain) =>
        Options.Brains.Contains(brain)
            ? GetRefusal("brain", sent => sent.Brain, brain)
            : $"Must be one of: {string.Join(", ", Options.Brains)}.";

    /// <inheritdoc cref="Api.Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<IEpisodeSettingsDto, T> getSent, T value) =>
        Refusal?.GetError(field, getSent, value);
}
