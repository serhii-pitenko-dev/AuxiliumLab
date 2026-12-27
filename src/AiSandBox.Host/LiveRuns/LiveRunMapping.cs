using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.LiveRuns;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class LiveRunMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    public static LiveRunSettings ToSettings(this StartLiveRunDto dto)
    {
        var defaults = new LiveRunSettings();
        return new LiveRunSettings
        {
            Map = dto.ToMap(),
            EnemyAmount = dto.ToAmount(),
            MaxTurns = dto.MaxTurns ?? defaults.MaxTurns,
            ActorSpeed = dto.ActorSpeed ?? defaults.ActorSpeed,
            VisionRadius = dto.VisionRadius ?? defaults.VisionRadius,
            ActorBrain = dto.ToBrain() ?? defaults.ActorBrain,
            ModelId = dto.ModelId,
            Enemies = dto.ToEnemies(),
        };
    }

    public static LiveRunDto ToDto(this LiveRun liveRun) => new()
    {
        Id = liveRun.Id,
        State = liveRun.State.ToString(),
        Width = liveRun.Settings.Map.Width,
        Height = liveRun.Settings.Map.Height,
        BlockSharePercent = liveRun.Settings.Map.BlockSharePercent,
        MaxTurns = liveRun.Settings.MaxTurns,
        ActorSpeed = liveRun.Settings.ActorSpeed,
        VisionRadius = liveRun.Settings.VisionRadius,
        Brain = liveRun.Settings.ActorBrain.ToString(),
        ModelId = liveRun.Settings.ModelId,
        ModelName = liveRun.Model?.Name,
        ModelDeleted = liveRun.Model?.IsDeleted is true,
        Enemies = liveRun.Settings.Enemies.ToDto(
            liveRun.Settings.EnemyAmount, liveRun.Settings.Map, liveRun.EnemyModel),
        Seed = liveRun.Seed,
        Steps = liveRun.Steps,
        AllSteps = liveRun.AllSteps,
        Turns = liveRun.Turns,
        Outcome = liveRun.Outcome?.ToString(),
        CaughtBy = liveRun.CaughtBy,
        Failure = liveRun.Failure is { } failure
            ? new LiveRunFailureDto(failure.Code, failure.Step, failure.TraceId)
            : null,
    };
}
