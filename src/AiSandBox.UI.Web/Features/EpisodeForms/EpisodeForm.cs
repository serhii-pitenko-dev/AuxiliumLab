using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>The state of one <see cref="EpisodeSettingsFields"/>. It begins with the defaults of Host.</summary>
public sealed class EpisodeForm
{
    private PresetDto? chosen;

    /// <summary>What the form was filled with, see <see cref="FillWith"/>.</summary>
    private EpisodeValues? filled;

    internal EpisodeForm(OptionsDto options)
    {
        Options = options;
        HeroBrains = new SideBrains(ActorSides.Hero, options.Brains);
        EnemyBrains = new SideBrains(ActorSides.Enemy, options.Enemies.Brains);
        Settings = EpisodeSettings.From(options);
    }

    internal OptionsDto Options { get; }

    internal SideBrains HeroBrains { get; }

    internal SideBrains EnemyBrains { get; }

    /// <summary>The current values of the fields. Another object after a preset has filled them.</summary>
    internal EpisodeSettings Settings { get; private set; }

    /// <summary>
    /// The chosen preset for as long as the fields have its values, so that it can be chosen again after a change.
    /// </summary>
    internal PresetDto? Preset => chosen is not null && Settings.IsSameAs(EpisodeSettings.From(chosen)) ? chosen : null;

    internal BrainChoice Brain => new(Settings.Brain, Settings.ModelId);

    internal BrainChoice EnemyBrain => new(Settings.EnemyBrain, Settings.EnemyModelId);

    /// <summary>A trained model plays only with the vision radius that it was trained with.</summary>
    internal bool IsVisionRadiusFixed => Settings.ModelId is not null;

    /// <inheritdoc cref="IsVisionRadiusFixed"/>
    internal bool IsEnemyVisionRadiusFixed => Settings.EnemyModelId is not null;

    /// <summary>For the size of the map. Null while a field it depends on is empty or not valid.</summary>
    internal int? EnemyCount => EnemyAmounts.GetCount(
        Options.Enemies,
        Settings.EnemyWay,
        Settings.EnemyValue,
        LimitTexts.GetErrorOfRequired(Options.Width, Settings.Width) is null ? Settings.Width : null,
        LimitTexts.GetErrorOfRequired(Options.Height, Settings.Height) is null ? Settings.Height : null);

    /// <summary>For the enemies on the map. Null while its size is not valid.</summary>
    internal EnemyRoom? EnemyRoom =>
        LimitTexts.GetErrorOfRequired(Options.Width, Settings.Width) is null
            && LimitTexts.GetErrorOfRequired(Options.Height, Settings.Height) is null
            ? new EnemyRoom(
                Settings.Width!.Value,
                Settings.Height!.Value,
                Options.Enemies.Distance,
                Settings.EnemyDistance,
                Options.BlockSharePercent,
                Settings.BlockSharePercent)
            : null;

    /// <summary>The last request with these settings, if it was refused.</summary>
    internal Refusal? Refusal { get; set; }

    internal void Fill(PresetDto preset)
    {
        chosen = preset;
        Settings = EpisodeSettings.From(preset);
    }

    /// <summary>With the values of something that exists. No default preset replaces them, also when they are the defaults.</summary>
    internal void FillWith(EpisodeValues values)
    {
        chosen = null;
        filled = values;
        Settings = values.Settings with { };
    }

    /// <summary>Fills the form unless it has got other values, or the user has already chosen a preset or changed a field.</summary>
    internal void StartWith(PresetDto preset)
    {
        if (chosen is null && filled is null && Settings == EpisodeSettings.From(Options))
        {
            Fill(preset);
        }
    }

    /// <summary>The vision radius of a model comes with it, and stays when another brain is chosen afterwards.</summary>
    internal void Choose(BrainChoice choice, ModelList models)
    {
        Settings.Brain = choice.Brain;
        Settings.ModelId = choice.ModelId;
        if (models.Find(choice.ModelId, ActorSides.Hero) is { } model)
        {
            Settings.VisionRadius = model.VisionRadius;
        }
    }

    /// <summary><see cref="Choose"/> for the enemies.</summary>
    internal void ChooseForEnemies(BrainChoice choice, ModelList models)
    {
        Settings.EnemyBrain = choice.Brain;
        Settings.EnemyModelId = choice.ModelId;
        if (models.Find(choice.ModelId, ActorSides.Enemy) is { } model)
        {
            Settings.EnemyVisionRadius = model.VisionRadius;
        }
    }

    /// <summary>What has filled the form has the name of its model, so that it is there without the list of the models.</summary>
    internal string? GetBrainLabel(BrainChoice? choice, ModelList models) => HeroBrains.GetLabel(
        choice,
        models,
        id => chosen?.ModelId == id ? chosen.ModelName : filled?.Settings.ModelId == id ? filled.ModelName : null);

    /// <inheritdoc cref="GetBrainLabel"/>
    internal string? GetEnemyBrainLabel(BrainChoice? choice, ModelList models) => EnemyBrains.GetLabel(
        choice,
        models,
        id => chosen?.Enemies.ModelId == id ? chosen.Enemies.ModelName
            : filled?.Settings.EnemyModelId == id ? filled.EnemyModelName
            : null);

    internal EpisodeForm Copy() => new(Options) { chosen = chosen, filled = filled, Settings = Settings with { } };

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

    internal string? GetBrainError(BrainChoice? choice, ModelList models) => HeroBrains.GetError(
        choice,
        models,
        id => GetRefusal("modelId", sent => sent.ModelId, id),
        brain => GetRefusal("brain", sent => sent.Brain, brain));

    internal string? GetEnemyBrainError(BrainChoice? choice, ModelList models) => EnemyBrains.GetError(
        choice,
        models,
        id => GetRefusal("enemies.modelId", sent => sent.Enemies?.ModelId, id),
        brain => GetRefusal("enemies.brain", sent => sent.Enemies?.Brain, brain));

    internal string? GetEnemyWayError(EnemyWay way) =>
        GetRefusal("enemies.way", sent => EnemyAmounts.GetWay(sent.Enemies?.Way), way);

    /// <summary>Of the value and of the number that it gives on this map.</summary>
    internal string? GetEnemyValueError(decimal? value)
    {
        var way = Settings.EnemyWay;
        if (EnemyAmounts.GetError(Options.Enemies, way, value) is { } error)
        {
            return error;
        }

        var amount = new EnemyAmount(way, value!.Value);
        return EnemyRoom?.GetError(amount, "on a map")
            ?? GetRefusal(
                EnemyAmounts.GetField(way),
                sent => (EnemyAmounts.Get(sent.Enemies), sent.Width, sent.Height, sent.BlockSharePercent, sent.Enemies?.Distance),
                (amount, Settings.Width, Settings.Height, Settings.BlockSharePercent, Settings.ToEnemies()?.Distance));
    }

    /// <summary>
    /// All actors together have a limit of steps for one episode. Host says it at the turns too, so what it said holds only as
    /// long as nothing of the sum has changed.
    /// </summary>
    internal string? GetMaxTurnsError(int? turns)
    {
        // Too many enemies are an error of their own.
        if (Settings is { ActorSpeed: { } speed, EnemySpeed: { } enemySpeed }
            && EnemyCount is > 0 and { } count
            && count <= (EnemyRoom?.Limit ?? EnemyAmount.MaxCount)
            && turns * (speed + ((long)count * enemySpeed)) > Options.MaxEpisodeSteps)
        {
            return GetErrorOfAllSteps(Options.MaxEpisodeSteps, speed + ((long)count * enemySpeed));
        }

        var enemies = Settings.ToEnemies();
        return GetRefusal(
            "maxTurns",
            sent => (sent.MaxTurns, sent.Width, sent.Height, sent.ActorSpeed, EnemyAmounts.Get(sent.Enemies), sent.Enemies?.Speed),
            (turns, Settings.Width, Settings.Height, Settings.ActorSpeed, EnemyAmounts.Get(enemies), enemies?.Speed));
    }

    /// <inheritdoc cref="Api.Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<IEpisodeSettingsDto, T> getSent, T value) =>
        Refusal?.GetError(field, getSent, value);

    /// <summary>The turns are too many for the sum of the steps of all actors.</summary>
    internal static string GetErrorOfAllSteps(int maxEpisodeSteps, long stepsPerTurn) =>
        $"At most {Format.Count(maxEpisodeSteps / stepsPerTurn)}: all actors together can make "
        + $"{Format.Count(maxEpisodeSteps)} steps.";
}
