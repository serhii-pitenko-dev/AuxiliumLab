using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Trainings;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class TrainingMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    /// <param name="dto">The request.</param>
    /// <param name="seed">The given or the random one.</param>
    /// <param name="requestKey">Null: always a new training.</param>
    public static StartTrainingCommand ToCommand(this StartTrainingDto dto, long seed, string? requestKey)
    {
        var defaults = new TrainingSettings();
        var settings = new TrainingSettings
        {
            BlockSharePercent = dto.BlockSharePercent ?? defaults.BlockSharePercent,
            ActorSpeed = dto.ActorSpeed ?? defaults.ActorSpeed,
            VisionRadius = dto.VisionRadius ?? defaults.VisionRadius,
            ExitReward = dto.ExitReward ?? defaults.ExitReward,
            Penalty = dto.Penalty ?? defaults.Penalty,
            ThresholdPercent = dto.ThresholdPercent ?? defaults.ThresholdPercent,
        };
        return new StartTrainingCommand(
            settings,
            seed,
            dto.Stages is null ? null : [.. dto.Stages.Select(stage => ToSettings(stage!, settings.ActorSpeed))],
            dto.Name,
            requestKey);
    }

    /// <summary>The API has only trainings of the hero without enemies yet, and in them all these settings are given.</summary>
    public static TrainingDto ToDto(this TrainingProgress training) => new()
    {
        Id = training.Id,
        Name = training.Name,
        State = training.State.ToString(),
        BlockSharePercent = training.Settings.BlockSharePercent,
        ActorSpeed = training.Settings.ActorSpeed,
        VisionRadius = training.Settings.VisionRadius,
        ExitReward = RecordingMapping.WithoutZerosAtTheEnd(training.Settings.ExitReward.GetValueOrDefault()),
        Penalty = RecordingMapping.WithoutZerosAtTheEnd(training.Settings.Penalty.GetValueOrDefault()),
        ThresholdPercent = training.Settings.ThresholdPercent.GetValueOrDefault(),
        Seed = training.Seed,
        Stages = [.. training.Stages.Select(ToDto)],
        LearningParameters = training.Trainer?.LearningParameters,
        Versions = training.Trainer?.Versions,
        Created = training.Created,
        Started = training.Started,
        Ended = training.Ended,
        RunningSeconds = training.RunningSeconds,
        ThresholdNotReached = training.ThresholdNotReached,
        Failure = training.Failure is { } failure
            ? new TrainingFailureDto(
                failure.Reason.ToString(),
                failure.Time,
                failure.Stage,
                failure.Episodes,
                failure.TraceId,
                failure.TrainerText)
            : null,
        HasUsableModel = training.HasUsableModel,
        Queue = training.Queue?.ToDto(),
    };

    public static TrainingSummaryDto ToDto(this TrainingSummary training) => new()
    {
        Id = training.Id,
        Name = training.Name,
        State = training.State.ToString(),
        CurrentStage = training.CurrentStage is { } stage ? ToDto(stage) : null,
        Created = training.Created,
        RunningSeconds = training.RunningSeconds,
        Queue = training.Queue?.ToDto(),
    };

    public static ProposedStageDto ToDto(this TrainingStageSettings stage) =>
        new(stage.Width, stage.Height, stage.Episodes, stage.MaxTurns);

    private static TrainingStageSettings ToSettings(StartTrainingStageDto dto, int actorSpeed)
    {
        var (width, height) = (dto.Width!.Value, dto.Height!.Value);
        return new TrainingStageSettings(
            width,
            height,
            dto.Episodes ?? ProposedStages.DefaultEpisodes,
            dto.MaxTurns ?? ProposedStages.GetDefaultTurns(width, height, actorSpeed));
    }

    private static TrainingStageDto ToDto(TrainingStageProgress stage) => new()
    {
        Number = stage.Number,
        Width = stage.Settings.Width,
        Height = stage.Settings.Height,
        EpisodesToPlay = stage.Settings.Episodes,
        MaxTurns = stage.Settings.MaxTurns,
        Games = stage.Games,
        StepsPerGame = stage.StepsPerGame.GetValueOrDefault(),
        State = stage.State.ToString(),
        Episodes = stage.Episodes,
        FoundExitRate = stage.FoundExitRate,
        AverageWonSteps = stage.AverageWonSteps,
        RunningSeconds = stage.RunningSeconds,
    };
}
