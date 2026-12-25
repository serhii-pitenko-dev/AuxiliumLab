using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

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
    internal PresetDto? Preset => chosen is not null && Settings.IsSameAs(EpisodeSettings.From(chosen)) ? chosen : null;

    internal BrainChoice Brain => new(Settings.Brain, Settings.ModelId);

    /// <summary>A trained model plays only with the vision radius that it was trained with.</summary>
    internal bool IsVisionRadiusFixed => Settings.ModelId is not null;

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

    /// <summary>The vision radius of a model comes with it, and stays when another brain is chosen afterwards.</summary>
    internal void Choose(BrainChoice choice, ModelList models)
    {
        Settings.Brain = choice.Brain;
        Settings.ModelId = choice.ModelId;
        if (models.Find(choice.ModelId) is { } model)
        {
            Settings.VisionRadius = model.VisionRadius;
        }
    }

    /// <summary>The brains without a model, then the models.</summary>
    internal IEnumerable<BrainChoice> GetBrains(ModelList models) =>
    [
        .. Options.Brains.Where(brain => brain != Brains.TrainedModel).Select(brain => new BrainChoice(brain)),
        .. models.Items.Select(model => BrainChoice.Of(model.Id)),
    ];

    /// <summary>A preset has the name of its model, so that it is there without the list of the models.</summary>
    internal string? GetBrainLabel(BrainChoice? choice, ModelList models) => choice switch
    {
        null => null,
        { ModelId: null } => choice.Brain,
        { ModelId: { } id } when models.Find(id) is { } model => ModelList.GetLabel(model),
        { ModelId: { } id } => chosen?.ModelId == id ? chosen.ModelName : $"Model {id}",
    };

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
        ModelId = Settings.ModelId,
        Enemies = Settings.ToEnemies(),
    };

    internal string? GetBrainError(BrainChoice? choice, ModelList models) => choice switch
    {
        // Host has the last word while the models are not known.
        { ModelId: { } id } => models.IsAvailable && models.Find(id) is null
            ? "This model cannot be chosen, or no longer."
            : GetRefusal("modelId", sent => sent.ModelId, id),
        _ when GetBrains(models).Contains(choice) =>
            GetRefusal("brain", sent => sent.Brain, choice!.Brain),
        _ => $"Must be one of: {string.Join(", ", GetBrains(models).Select(brain => GetBrainLabel(brain, models)))}.",
    };

    internal string? GetEnemyBrainError(string? brain) =>
        Options.Enemies.Brains.Contains(brain)
            ? GetRefusal("enemies.brain", sent => sent.Enemies?.Brain, brain)
            : $"Must be one of: {string.Join(", ", Options.Enemies.Brains)}.";

    /// <summary>
    /// All actors together have a limit of steps for one episode. Host says it at the turns too, so what it said holds only as
    /// long as nothing of the sum has changed.
    /// </summary>
    internal string? GetMaxTurnsError(int? turns)
    {
        if (Settings is { ActorSpeed: { } speed, EnemyCount: > 0 and { } count, EnemySpeed: { } enemySpeed }
            && turns * (speed + ((long)count * enemySpeed)) > Options.MaxEpisodeSteps)
        {
            var most = Options.MaxEpisodeSteps / (speed + ((long)count * enemySpeed));
            return $"At most {Format.Count(most)}: all actors together can make {Format.Count(Options.MaxEpisodeSteps)} steps.";
        }

        var enemies = Settings.ToEnemies();
        return GetRefusal(
            "maxTurns",
            sent => (sent.MaxTurns, sent.ActorSpeed, sent.Enemies?.Count, sent.Enemies?.Speed),
            (turns, Settings.ActorSpeed, enemies?.Count, enemies?.Speed));
    }

    /// <inheritdoc cref="Api.Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<IEpisodeSettingsDto, T> getSent, T value) =>
        Refusal?.GetError(field, getSent, value);
}
