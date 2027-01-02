using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Trainings;

/// <summary>Where a setting that varies stands in the request of a single training.</summary>
/// <param name="Common">The fields of a <see cref="StartTrainingDto"/> that have it: their paths and what was given there.</param>
/// <param name="IsWhole">Only whole numbers are possible, in a training with these common settings. Never for a brain.</param>
/// <param name="Set">The training with this number. Null for a brain.</param>
internal sealed record VaryingField(
    IReadOnlyList<(string Path, Func<StartTrainingDto, object?> Get)> Common,
    Func<StartTrainingDto, bool> IsWhole,
    Func<StartTrainingDto, decimal, StartTrainingDto>? Set)
{
    public static VaryingField Of(VaryingSetting setting) => setting switch
    {
        VaryingSetting.BlockSharePercent => Whole(
            nameof(StartTrainingDto.BlockSharePercent),
            dto => dto.BlockSharePercent,
            (dto, number) => dto with { BlockSharePercent = number }),
        VaryingSetting.ActorSpeed => Whole(
            nameof(StartTrainingDto.ActorSpeed), dto => dto.ActorSpeed, (dto, number) => dto with { ActorSpeed = number }),
        VaryingSetting.VisionRadius => Whole(
            nameof(StartTrainingDto.VisionRadius), dto => dto.VisionRadius, (dto, number) => dto with { VisionRadius = number }),
        VaryingSetting.ActorBrain => new VaryingField(
            [(nameof(StartTrainingDto.Brain), dto => dto.Brain), (nameof(StartTrainingDto.ModelId), dto => dto.ModelId)],
            _ => false,
            null),
        VaryingSetting.ThresholdPercent => Whole(
            nameof(StartTrainingDto.ThresholdPercent),
            dto => dto.ThresholdPercent,
            (dto, number) => dto with { ThresholdPercent = number }),
        VaryingSetting.LearningsPerPhase => Whole(
            nameof(StartTrainingDto.LearningsPerPhase),
            dto => dto.LearningsPerPhase,
            (dto, number) => dto with { LearningsPerPhase = number }),
        VaryingSetting.ExitReward => Decimal(
            nameof(StartTrainingDto.ExitReward), dto => dto.ExitReward, (dto, number) => dto with { ExitReward = number }),
        VaryingSetting.CaughtPenalty => Decimal(
            nameof(StartTrainingDto.CaughtPenalty), dto => dto.CaughtPenalty, (dto, number) => dto with { CaughtPenalty = number }),
        VaryingSetting.Penalty => Decimal(
            nameof(StartTrainingDto.Penalty), dto => dto.Penalty, (dto, number) => dto with { Penalty = number }),
        VaryingSetting.WallPenalty => Decimal(
            nameof(StartTrainingDto.WallPenalty), dto => dto.WallPenalty, (dto, number) => dto with { WallPenalty = number }),

        // The way is common and says in which of the two fields the value is.
        VaryingSetting.EnemyValue => new VaryingField(
            [
                (GetPathOfEnemies(nameof(EnemySettingsDto.Count)), dto => dto.Enemies?.Count),
                (GetPathOfEnemies(nameof(EnemySettingsDto.Value)), dto => dto.Enemies?.Value),
            ],
            HasFixedNumber,
            (dto, number) => WithEnemies(dto, enemies => HasFixedNumber(dto)
                ? enemies with { Count = ToWhole(number) }
                : enemies with { Value = number })),
        VaryingSetting.EnemyDistance => OfEnemies(
            nameof(EnemySettingsDto.Distance), enemies => enemies.Distance, (enemies, number) => enemies with { Distance = number }),
        VaryingSetting.EnemySpeed => OfEnemies(
            nameof(EnemySettingsDto.Speed), enemies => enemies.Speed, (enemies, number) => enemies with { Speed = number }),
        VaryingSetting.EnemyVisionRadius => OfEnemies(
            nameof(EnemySettingsDto.VisionRadius),
            enemies => enemies.VisionRadius,
            (enemies, number) => enemies with { VisionRadius = number }),
        VaryingSetting.EnemyBrain => new VaryingField(
            [
                (GetPathOfEnemies(nameof(EnemySettingsDto.Brain)), dto => dto.Enemies?.Brain),
                (GetPathOfEnemies(nameof(EnemySettingsDto.ModelId)), dto => dto.Enemies?.ModelId),
            ],
            _ => false,
            null),
        VaryingSetting.EnemyCatchReward => OfRewards(
            nameof(EnemyRewardsDto.CatchReward), rewards => rewards.CatchReward, (rewards, number) => rewards with { CatchReward = number }),
        VaryingSetting.EnemyCatchBonus => OfRewards(
            nameof(EnemyRewardsDto.CatchBonus), rewards => rewards.CatchBonus, (rewards, number) => rewards with { CatchBonus = number }),
        VaryingSetting.EnemyExitPenalty => OfRewards(
            nameof(EnemyRewardsDto.ExitPenalty), rewards => rewards.ExitPenalty, (rewards, number) => rewards with { ExitPenalty = number }),
        VaryingSetting.EnemyPenalty => OfRewards(
            nameof(EnemyRewardsDto.Penalty), rewards => rewards.Penalty, (rewards, number) => rewards with { Penalty = number }),
        VaryingSetting.EnemyWallPenalty => OfRewards(
            nameof(EnemyRewardsDto.WallPenalty), rewards => rewards.WallPenalty, (rewards, number) => rewards with { WallPenalty = number }),
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
    };

    public static bool IsBrain(VaryingSetting setting) => setting is VaryingSetting.ActorBrain or VaryingSetting.EnemyBrain;

    /// <summary>The training with this brain for the side that the setting belongs to.</summary>
    public static StartTrainingDto SetBrain(StartTrainingDto training, VaryingSetting setting, VaryingBrainDto brain) =>
        setting == VaryingSetting.ActorBrain
            ? training with { Brain = brain.Brain, ModelId = brain.ModelId }
            : WithEnemies(training, enemies => enemies with { Brain = brain.Brain, ModelId = brain.ModelId });

    private static VaryingField Whole(
        string path, Func<StartTrainingDto, int?> get, Func<StartTrainingDto, int, StartTrainingDto> set) =>
        new([(path, dto => get(dto))], _ => true, (dto, number) => set(dto, ToWhole(number)));

    private static VaryingField Decimal(
        string path, Func<StartTrainingDto, decimal?> get, Func<StartTrainingDto, decimal, StartTrainingDto> set) =>
        new([(path, dto => get(dto))], _ => false, set);

    private static VaryingField OfEnemies(
        string name, Func<EnemySettingsDto, int?> get, Func<EnemySettingsDto, int, EnemySettingsDto> set) => Whole(
        GetPathOfEnemies(name),
        dto => dto.Enemies is { } enemies ? get(enemies) : null,
        (dto, number) => WithEnemies(dto, enemies => set(enemies, number)));

    private static VaryingField OfRewards(
        string name, Func<EnemyRewardsDto, decimal?> get, Func<EnemyRewardsDto, decimal, EnemyRewardsDto> set) => Decimal(
        $"{nameof(StartTrainingDto.EnemyRewards)}.{name}",
        dto => dto.EnemyRewards is { } rewards ? get(rewards) : null,
        (dto, number) => dto with { EnemyRewards = set(dto.EnemyRewards ?? new EnemyRewardsDto(), number) });

    private static StartTrainingDto WithEnemies(StartTrainingDto dto, Func<EnemySettingsDto, EnemySettingsDto> change) =>
        dto with { Enemies = change(dto.Enemies ?? new EnemySettingsDto()) };

    private static bool HasFixedNumber(StartTrainingDto dto) =>
        dto.Enemies?.Way is not { } way || string.Equals(way, nameof(EnemyWay.FixedNumber), StringComparison.OrdinalIgnoreCase);

    /// <summary>One that is too large for an int is outside every limit, and so is the largest int.</summary>
    private static int ToWhole(decimal number) => (int)Math.Clamp(number, int.MinValue, int.MaxValue);

    private static string GetPathOfEnemies(string field) => $"{nameof(StartTrainingDto.Enemies)}.{field}";
}
