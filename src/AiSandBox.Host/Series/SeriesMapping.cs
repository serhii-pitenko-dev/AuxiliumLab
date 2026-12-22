using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class SeriesMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    /// <param name="dto">The request.</param>
    /// <param name="seed">The given or the random one.</param>
    public static StartSeriesCommand ToCommand(this StartSeriesDto dto, long seed) => new(
        dto.ToSettings(),
        seed,
        dto.Threads,
        dto.Recording?.ToSettings(),
        dto.StartFrom is { } from ? new RecordingStep(from.SeriesId!.Value, from.Episode!.Value, from.Step!.Value) : null,
        dto.Map?.ToState());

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
        Brain = progress.Settings.ActorBrain.ToString(),
        Seed = progress.Seed,
        Threads = progress.Threads,
        Done = progress.Done,
        Left = progress.Left,
        Won = progress.Won,
        Lost = progress.Lost,
        Failed = progress.Failed,
        RunningSeconds = progress.RunningSeconds,
        EpisodesPerSecond = progress.EpisodesPerSecond,
        SecondsLeft = progress.SecondsLeft,
        Created = progress.Created,
        FirstStarted = progress.FirstStarted,
        Ended = progress.Ended,
        FailureReason = progress.FailureReason?.ToString(),
        LastErrorCode = progress.LastErrorCode,
    };

    private static SeriesSettings ToSettings(this StartSeriesDto dto)
    {
        var defaults = new SeriesSettings { Episodes = dto.Episodes!.Value };
        var defaultMap = new MapSettings();
        return defaults with
        {
            Map = dto.StartFrom is not null || dto.Map is not null
                ? null
                : new MapSettings
                {
                    Width = dto.Width ?? defaultMap.Width,
                    Height = dto.Height ?? defaultMap.Height,
                    BlockSharePercent = dto.BlockSharePercent ?? defaultMap.BlockSharePercent,
                },
            MaxTurns = dto.MaxTurns ?? defaults.MaxTurns,
            ActorSpeed = dto.ActorSpeed ?? defaults.ActorSpeed,
            ActorBrain = dto.Brain is null ? defaults.ActorBrain : Enum.Parse<BrainKind>(dto.Brain, ignoreCase: true),
        };
    }

    private static MapSourceDto ToDto(this ReadyMapSource? readyMap) => readyMap switch
    {
        null => new MapSourceDto(MapSourceDto.Generated),
        { From: { } from } => new MapSourceDto(MapSourceDto.Recording, from.SeriesId, from.Episode, from.Step),
        _ => new MapSourceDto(MapSourceDto.Json),
    };
}
