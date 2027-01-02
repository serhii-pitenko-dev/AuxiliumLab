using AiSandBox.Api.Dtos;
using AiSandBox.Host.Trainings;
using AiSandBox.Host.Validation;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

/// <summary>The same constants and defaults that the validators and the mapping of the requests use.</summary>
[ApiController]
[Route("api/options")]
public sealed class OptionsController : ControllerBase
{
    [HttpGet]
    public ActionResult<OptionsDto> Get(
        [FromServices] ProcessorCount processors,
        [FromServices] IGetDefaultThreads getDefaultThreads)
    {
        var defaults = new LiveRunSettings();
        return new OptionsDto
        {
            Processors = processors.Value,
            Brains = [.. SideBrains.Get(ActorSide.Hero).Select(brain => brain.ToString())],
            DefaultBrain = defaults.ActorBrain.ToString(),
            Episodes = new LimitsDto(SeriesLimits.MinEpisodes, SeriesLimits.MaxEpisodes, Default: null),
            Width = new LimitsDto(EpisodeLimits.MinWidth, EpisodeLimits.MaxWidth, defaults.Map.Width),
            Height = new LimitsDto(EpisodeLimits.MinHeight, EpisodeLimits.MaxHeight, defaults.Map.Height),
            BlockSharePercent = new LimitsDto(
                EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent, defaults.Map.BlockSharePercent),
            MaxTurns = new LimitsDto(EpisodeLimits.MinTurns, EpisodeLimits.MaxTurns, defaults.MaxTurns),
            ActorSpeed = new LimitsDto(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed, defaults.ActorSpeed),
            VisionRadius = new LimitsDto(
                EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius, defaults.VisionRadius),
            Threads = new LimitsDto(SeriesLimits.MinThreads, processors.Value, getDefaultThreads.Execute()),
            Enemies = GetEnemyOptions(defaults),
            MaxEpisodeSteps = EpisodeLimits.MaxEpisodeSteps,
            Recording = new RecordingOptionsDto
            {
                Outcomes = Enum.GetNames<EpisodeOutcome>(),
                Steps = new LimitsDto(RecordingLimits.MinSteps, RecordingLimits.MaxSteps, Default: null),
                Path = new LimitsDto(RecordingLimits.MinPath, RecordingLimits.MaxPath, Default: null),
                PathDecimals = RecordingLimits.PathDecimals,
                Maximum = new LimitsDto(
                    RecordingLimits.MinMaximum, RecordingLimits.MaxMaximum, new RecordingSettings().Maximum),
            },
            Training = GetTrainingOptions(),
        };
    }

    private static EnemyOptionsDto GetEnemyOptions(LiveRunSettings defaults) => new()
    {
        Ways = Enum.GetNames<EnemyWay>(),
        Count = new LimitsDto(EpisodeLimits.MinEnemies, EpisodeLimits.MaxEnemies, defaults.Map.EnemyCount),
        Value = new DecimalLimitsDto(0, EnemyAmount.MaxValue, Default: 0),
        ValueDecimals = EnemyAmount.MaxDecimals,
        Distance = new LimitsDto(
            EpisodeLimits.MinEnemyDistance, EpisodeLimits.MaxEnemyDistance, defaults.Map.EnemyDistance),
        Speed = new LimitsDto(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed, defaults.Enemies.Speed),
        VisionRadius = new LimitsDto(
            EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius, defaults.Enemies.VisionRadius),
        Brains = [.. SideBrains.Get(ActorSide.Enemy).Select(brain => brain.ToString())],
        DefaultBrain = defaults.Enemies.Brain.ToString(),
    };

    private static TrainingOptionsDto GetTrainingOptions()
    {
        var defaults = new TrainingSettings();
        return new TrainingOptionsDto
        {
            Modes = [.. LearningModes.All.Select(mode => mode.ToDto())],
            LearningsPerPhase = new LimitsDto(
                TrainingLimits.MinLearningsPerPhase,
                TrainingLimits.MaxLearningsPerPhase,
                TrainingSettings.GetDefaults(LearningMode.BothInTurns, hasEnemies: true).LearningsPerPhase),
            Width = new LimitsDto(TrainingLimits.MinWidth, TrainingLimits.MaxWidth, Default: null),
            Height = new LimitsDto(TrainingLimits.MinHeight, TrainingLimits.MaxHeight, Default: null),
            ProposalWidth = new LimitsDto(ProposedStages.MinWidth, TrainingLimits.MaxWidth, TrainingLimits.DefaultWidth),
            ProposalHeight = new LimitsDto(ProposedStages.MinHeight, TrainingLimits.MaxHeight, TrainingLimits.DefaultHeight),
            Stages = new LimitsDto(TrainingLimits.MinStages, TrainingLimits.MaxStages, Default: null),
            BlockSharePercent = new LimitsDto(
                EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent, defaults.BlockSharePercent),
            ActorSpeed = new LimitsDto(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed, defaults.ActorSpeed),
            VisionRadius = new LimitsDto(
                TrainingLimits.MinVisionRadius, TrainingLimits.MaxVisionRadius, defaults.VisionRadius),
            ExitReward = new DecimalLimitsDto(
                TrainingLimits.MinExitReward, TrainingLimits.MaxExitReward, defaults.ExitReward!.Value),
            Penalty = new DecimalLimitsDto(
                TrainingLimits.MinPenalty, TrainingLimits.MaxPenalty, defaults.Penalty!.Value),
            WallPenalty = new DecimalLimitsDto(
                TrainingLimits.MinWallPenalty, TrainingLimits.MaxPenalty, defaults.WallPenalty!.Value),
            CatchBonus = new DecimalLimitsDto(
                TrainingLimits.MinCatchBonus, TrainingLimits.MaxCatchBonus, new EnemyRewardSettings().CatchBonus),
            RewardDecimals = TrainingLimits.MaxRewardDecimals,
            WallPenaltyDecimals = TrainingLimits.MaxWallPenaltyDecimals,
            ThresholdPercent = new LimitsDto(
                TrainingLimits.MinThresholdPercent, TrainingLimits.MaxThresholdPercent, defaults.ThresholdPercent),
            ThresholdPercentWithoutEnemies = TrainingSettings.ThresholdPercentWithoutEnemies,
            LatestEpisodes = TrainingLimits.LatestEpisodes,
            Episodes = new LimitsDto(
                TrainingLimits.MinEpisodes, TrainingLimits.MaxEpisodes, ProposedStages.DefaultEpisodes),
            MaxTurns = new LimitsDto(TrainingLimits.MinTurns, TrainingLimits.MaxTurns, Default: null),
            MaxEpisodeSteps = TrainingLimits.MaxEpisodeSteps,
            Rollout = new RolloutRulesDto(
                RolloutRules.EpisodesPerGame,
                RolloutRules.MinStepsPerGame,
                RolloutRules.Steps,
                RolloutRules.MinGames,
                RolloutRules.MaxGames,
                RolloutRules.GamesWithEnemies,
                RolloutRules.DecisionsWithEnemies),
            MaxNameLength = TrainingLimits.MaxNameLength,
            Variants = new LimitsDto(ExperimentLimits.MinVariants, ExperimentLimits.MaxVariants, Default: null),
            MaxExperimentNameLength = ExperimentLimits.MaxNameLength,
        };
    }
}
