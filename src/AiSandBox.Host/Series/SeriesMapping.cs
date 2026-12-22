using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class SeriesMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    public static SeriesSettings ToSettings(this StartSeriesDto dto)
    {
        var defaults = new SeriesSettings { Episodes = dto.Episodes!.Value };
        var defaultMap = new MapSettings();
        return defaults with
        {
            Map = new MapSettings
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

    /// <summary>The maps are generated: the API cannot start a series on a ready map yet.</summary>
    public static SeriesDto ToDto(this SeriesProgress progress) => new()
    {
        Id = progress.Id,
        State = progress.State.ToString(),
        Episodes = progress.Settings.Episodes,
        Width = progress.Settings.Map!.Width,
        Height = progress.Settings.Map!.Height,
        BlockSharePercent = progress.Settings.Map!.BlockSharePercent,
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
}
