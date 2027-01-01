using AiSandBox.Api.Dtos;
using AiSandBox.Host.Trainings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class SeriesMapping
{
    private static readonly SeriesState[] Unfinished = [SeriesState.Running, SeriesState.Queued, SeriesState.Interrupted];

    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    /// <param name="dto">The request.</param>
    /// <param name="seed">The given or the random one.</param>
    /// <param name="requestKey">Null: always a new series.</param>
    public static StartSeriesCommand ToCommand(this StartSeriesDto dto, long seed, string? requestKey) => new(
        dto.ToSettings(),
        seed,
        dto.Threads,
        dto.Recording?.ToSettings(),
        dto.StartFrom is { } from ? new RecordingStep(from.SeriesId!.Value, from.Episode!.Value, from.Step!.Value) : null,
        dto.Map?.ToState(),
        requestKey,
        dto.UsesRadiusOfModel(),
        dto.UsesRadiusOfEnemyModel());

    /// <summary>The DTO must be valid.</summary>
    public static SeriesFilter ToFilter(this SeriesFilterDto dto) => new()
    {
        Origin = dto.Origin is null ? null : Enum.Parse<SeriesOrigin>(dto.Origin, ignoreCase: true),
        States = dto.Unfinished is true ? Unfinished : null,
    };

    public static ListedRowDto ToDto(this ListedSeries series) => new(series.Id, Name: null, series.State.ToString());

    public static SeriesDto ToDto(this SeriesProgress progress) => new()
    {
        Id = progress.Id,
        State = progress.State.ToString(),
        Episodes = progress.Settings.Episodes,
        // Exactly one of the two sources is there.
        Width = progress.ReadyMap?.Width ?? progress.Settings.Map!.Width,
        Height = progress.ReadyMap?.Height ?? progress.Settings.Map!.Height,
        BlockSharePercent = progress.Settings.Map?.BlockSharePercent,
        MapSource = progress.ReadyMap.ToDto(),
        Recording = progress.Recording?.ToDto(),
        Recordings = progress.Recordings,
        MaxTurns = progress.Settings.MaxTurns,
        ActorSpeed = progress.Settings.ActorSpeed,
        VisionRadius = progress.Settings.VisionRadius,
        Brain = progress.Settings.ActorBrain.ToString(),
        ModelId = progress.Settings.ModelId,
        ModelName = progress.Model?.Name,
        ModelDeleted = progress.Model?.IsDeleted is true,
        Enemies = progress.Settings.Enemies.ToDto(
            progress.Settings.EnemyAmount, progress.Settings.Map, progress.EnemyModel, progress.ReadyMap),
        Seed = progress.Seed,
        Threads = progress.Threads,
        RequestedThreads = progress.RequestedThreads,
        UsedThreads = progress.UsedThreads,
        Done = progress.Done,
        Left = progress.Left,
        Won = progress.Won,
        Lost = progress.Lost,
        Failed = progress.Failed,
        RunningSeconds = progress.RunningSeconds,
        SecondsPerEpisode = progress.SecondsPerEpisode,
        EpisodesPerSecond = progress.EpisodesPerSecond,
        SecondsLeft = progress.SecondsLeft,
        Created = progress.Created,
        FirstStarted = progress.FirstStarted,
        Ended = progress.Ended,
        FailureReason = progress.FailureReason?.ToString(),
        LastErrorCode = progress.LastErrorCode,
        Queue = progress.Queue?.ToDto(),
    };

    private static SeriesSettings ToSettings(this StartSeriesDto dto)
    {
        var defaults = new SeriesSettings { Episodes = dto.Episodes!.Value };
        var isGenerated = dto.StartFrom is null && dto.Map is null;
        return defaults with
        {
            Map = isGenerated ? dto.ToMap() : null,
            EnemyAmount = isGenerated ? dto.ToAmount() : null,
            MaxTurns = dto.MaxTurns ?? defaults.MaxTurns,
            ActorSpeed = dto.ActorSpeed ?? defaults.ActorSpeed,
            VisionRadius = dto.VisionRadius ?? defaults.VisionRadius,
            ActorBrain = dto.ToBrain() ?? defaults.ActorBrain,
            ModelId = dto.ModelId,
            Enemies = dto.ToEnemies(),
        };
    }

    private static MapSourceDto ToDto(this ReadyMapSource? readyMap) => readyMap switch
    {
        null => new MapSourceDto(MapSourceDto.Generated),
        { From: { } from } => new MapSourceDto(MapSourceDto.Recording, from.SeriesId, from.Episode, from.Step),
        _ => new MapSourceDto(MapSourceDto.Json),
    };
}
