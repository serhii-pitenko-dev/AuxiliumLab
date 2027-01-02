using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// A setting that can vary: its limits, and where it stands in the values of the form and in the request. The one table for the
/// common fields and for the cells of the variants.
/// </summary>
/// <param name="Setting">One of <see cref="VaryingSettings"/>.</param>
/// <param name="Path">Of its field in an error of Host. The value of the enemies has another one with a fixed number.</param>
/// <param name="Set">The values with this number. Not for a brain.</param>
/// <param name="Omit">The request without this setting.</param>
internal sealed record VaryingField(
    string Setting,
    string Path,
    Func<TrainingValues, decimal?, TrainingValues> Set,
    Func<StartTrainingDto, StartTrainingDto> Omit)
{
    /// <summary>What the training has, also the radius of a model. Null for a brain.</summary>
    public Func<TrainingConditions, decimal?> Get { get; private init; } = _ => null;

    /// <summary>Of a setting with whole numbers.</summary>
    public Func<TrainingConditions, LimitsDto>? Limits { get; private init; }

    /// <summary>Of a reward or penalty.</summary>
    public Func<TrainingOptionsDto, RewardLimits>? RewardLimits { get; private init; }

    /// <summary>For a brain and a vision radius: the side they belong to, one of <see cref="ActorSides"/>.</summary>
    public string? Side { get; private init; }

    public bool IsBrain { get; private init; }

    /// <summary>It has no meaning for a side that plays with a model.</summary>
    public bool IsVisionRadius => Side is not null && !IsBrain;

    /// <summary>It has no meaning in a training without enemies.</summary>
    public bool IsOfEnemies => Path.StartsWith("enem", StringComparison.Ordinal);

    private static readonly Dictionary<string, VaryingField> All = new VaryingField[]
    {
        Whole(
            VaryingSettings.BlockSharePercent, "blockSharePercent", item => item.Values.BlockSharePercent,
            (values, number) => values with { BlockSharePercent = number }, dto => dto with { BlockSharePercent = null },
            item => item.Options.BlockSharePercent),
        Whole(
            VaryingSettings.ActorSpeed, "actorSpeed", item => item.Values.ActorSpeed,
            (values, number) => values with { ActorSpeed = number }, dto => dto with { ActorSpeed = null },
            item => item.Options.ActorSpeed),
        Whole(
            VaryingSettings.VisionRadius, "visionRadius", item => item.VisionRadius,
            (values, number) => values with { OwnVisionRadius = number }, dto => dto with { VisionRadius = null },
            item => item.VisionRadiusLimits) with { Side = ActorSides.Hero },
        new(
            VaryingSettings.ActorBrain, "brain", (values, _) => values, dto => dto with { Brain = null, ModelId = null })
            { Side = ActorSides.Hero, IsBrain = true },
        Whole(
            VaryingSettings.ThresholdPercent, "thresholdPercent", item => item.ThresholdPercent,
            (values, number) => values with { OwnThresholdPercent = number, HasOwnThreshold = true },
            dto => dto with { ThresholdPercent = null }, item => item.Options.ThresholdPercent),
        Whole(
            VaryingSettings.LearningsPerPhase, "learningsPerPhase", item => item.Values.LearningsPerPhase,
            (values, number) => values with { LearningsPerPhase = number }, dto => dto with { LearningsPerPhase = null },
            item => item.Options.LearningsPerPhase),
        Reward(
            VaryingSettings.ExitReward, "exitReward", item => item.ExitReward, (values, number) => values with { ExitReward = number },
            dto => dto with { ExitReward = null }, options => new(options.ExitReward, options.RewardDecimals)),
        Reward(
            VaryingSettings.CaughtPenalty, "caughtPenalty", item => item.CaughtPenalty,
            (values, number) => values with { CaughtPenalty = number }, dto => dto with { CaughtPenalty = null }, GetPenalty),
        Reward(
            VaryingSettings.Penalty, "penalty", item => item.Penalty, (values, number) => values with { Penalty = number },
            dto => dto with { Penalty = null }, GetPenalty),
        Reward(
            VaryingSettings.WallPenalty, "wallPenalty", item => item.WallPenalty,
            (values, number) => values with { WallPenalty = number }, dto => dto with { WallPenalty = null }, GetWallPenalty),
        new(
            VaryingSettings.EnemyValue, "enemies.value", (values, number) => values with { EnemyValue = number },
            dto => OfEnemies(dto, enemies => enemies with { Count = null, Value = null }))
            { Get = item => item.Values.EnemyValue },
        Whole(
            VaryingSettings.EnemyDistance, "enemies.distance", item => item.Values.EnemyDistance,
            (values, number) => values with { EnemyDistance = number },
            dto => OfEnemies(dto, enemies => enemies with { Distance = null }), item => item.EnemyOptions.Distance),
        Whole(
            VaryingSettings.EnemySpeed, "enemies.speed", item => item.Values.EnemySpeed,
            (values, number) => values with { EnemySpeed = number },
            dto => OfEnemies(dto, enemies => enemies with { Speed = null }), item => item.EnemyOptions.Speed),
        Whole(
            VaryingSettings.EnemyVisionRadius, "enemies.visionRadius", item => item.EnemyVisionRadius,
            (values, number) => values with { OwnEnemyVisionRadius = number },
            dto => OfEnemies(dto, enemies => enemies with { VisionRadius = null }),
            item => item.EnemyVisionRadiusLimits) with { Side = ActorSides.Enemy },
        new(
            VaryingSettings.EnemyBrain, "enemies.brain", (values, _) => values,
            dto => OfEnemies(dto, enemies => enemies with { Brain = null, ModelId = null }))
            { Side = ActorSides.Enemy, IsBrain = true },

        // The limits of the two rewards are the same, and so are those of all penalties except the one for a hit.
        Reward(
            VaryingSettings.EnemyCatchReward, "enemyRewards.catchReward", item => item.CatchReward,
            (values, number) => values with { CatchReward = number },
            dto => OfRewards(dto, rewards => rewards with { CatchReward = null }),
            options => new(options.ExitReward, options.RewardDecimals)),
        Reward(
            VaryingSettings.EnemyCatchBonus, "enemyRewards.catchBonus", item => item.CatchBonus,
            (values, number) => values with { CatchBonus = number },
            dto => OfRewards(dto, rewards => rewards with { CatchBonus = null }),
            options => new(options.CatchBonus, options.RewardDecimals)),
        Reward(
            VaryingSettings.EnemyExitPenalty, "enemyRewards.exitPenalty", item => item.ExitPenalty,
            (values, number) => values with { ExitPenalty = number },
            dto => OfRewards(dto, rewards => rewards with { ExitPenalty = null }), GetPenalty),
        Reward(
            VaryingSettings.EnemyPenalty, "enemyRewards.penalty", item => item.EnemyPenalty,
            (values, number) => values with { EnemyPenalty = number },
            dto => OfRewards(dto, rewards => rewards with { Penalty = null }), GetPenalty),
        Reward(
            VaryingSettings.EnemyWallPenalty, "enemyRewards.wallPenalty", item => item.EnemyWallPenalty,
            (values, number) => values with { EnemyWallPenalty = number },
            dto => OfRewards(dto, rewards => rewards with { WallPenalty = null }), GetWallPenalty),
    }.ToDictionary(field => field.Setting, StringComparer.Ordinal);

    /// <summary>All that this UI knows, in the order of the form.</summary>
    public static IEnumerable<string> Settings => All.Keys;

    public static VaryingField Of(string setting) => All[setting];

    /// <summary>One that this UI does not know, for example of a later Host, is not offered.</summary>
    public static bool IsKnown(string setting) => All.ContainsKey(setting);

    /// <summary>The setting whose common field an error of Host belongs to. Null: it is no such field.</summary>
    public static string? FindSetting(string path) => path switch
    {
        "enemies.count" => VaryingSettings.EnemyValue,
        "modelId" => VaryingSettings.ActorBrain,
        "enemies.modelId" => VaryingSettings.EnemyBrain,
        _ => All.Values.FirstOrDefault(field => field.Path == path)?.Setting,
    };

    private static VaryingField Whole(
        string setting,
        string path,
        Func<TrainingConditions, int?> get,
        Func<TrainingValues, int?, TrainingValues> set,
        Func<StartTrainingDto, StartTrainingDto> omit,
        Func<TrainingConditions, LimitsDto> limits) =>
        new(setting, path, (values, number) => set(values, (int?)number), omit) { Get = item => get(item), Limits = limits };

    private static VaryingField Reward(
        string setting,
        string path,
        Func<TrainingValues, decimal?> get,
        Func<TrainingValues, decimal?, TrainingValues> set,
        Func<StartTrainingDto, StartTrainingDto> omit,
        Func<TrainingOptionsDto, RewardLimits> limits) =>
        new(setting, path, set, omit) { Get = item => get(item.Values), RewardLimits = limits };

    private static RewardLimits GetPenalty(TrainingOptionsDto options) => new(options.Penalty, options.RewardDecimals);

    private static RewardLimits GetWallPenalty(TrainingOptionsDto options) => new(options.WallPenalty, options.WallPenaltyDecimals);

    private static StartTrainingDto OfEnemies(StartTrainingDto dto, Func<EnemySettingsDto, EnemySettingsDto> change) =>
        dto with { Enemies = dto.Enemies is { } enemies ? change(enemies) : null };

    private static StartTrainingDto OfRewards(StartTrainingDto dto, Func<EnemyRewardsDto, EnemyRewardsDto> change) =>
        dto with { EnemyRewards = dto.EnemyRewards is { } rewards ? change(rewards) : null };
}
