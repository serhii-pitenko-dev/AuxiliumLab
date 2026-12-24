using AiSandBox.Simulation.Contracts;
using static AiSandBox.Simulation.Contracts.TrainingLimits;

namespace AiSandBox.Simulation.Domain;

/// <summary>Checks <see cref="TrainingLimits"/> and that the stages fit to the largest map.</summary>
internal static class TrainingSettingsValidator
{
    /// <exception cref="InvalidEpisodeSetupException">A setting is not valid.</exception>
    public static void Check(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        CheckLimits(nameof(TrainingSettings.LargestMap), settings.LargestMap, SideStep, MaxSide);
        if (settings.LargestMap % SideStep != 0)
        {
            throw Invalid(
                nameof(TrainingSettings.LargestMap), $"is {settings.LargestMap}, but must be a multiple of {SideStep}");
        }

        CheckLimits(
            nameof(TrainingSettings.BlockSharePercent),
            settings.BlockSharePercent,
            EpisodeLimits.MinBlockSharePercent,
            EpisodeLimits.MaxBlockSharePercent);
        CheckLimits(
            nameof(TrainingSettings.ActorSpeed),
            settings.ActorSpeed,
            EpisodeLimits.MinActorSpeed,
            EpisodeLimits.MaxActorSpeed);
        CheckLimits(
            nameof(TrainingSettings.VisionRadius), settings.VisionRadius, MinVisionRadius, MaxVisionRadius);
        CheckReward(nameof(TrainingSettings.ExitReward), settings.ExitReward, MinExitReward, MaxExitReward);
        CheckReward(nameof(TrainingSettings.Penalty), settings.Penalty, MinPenalty, MaxPenalty);
        CheckLimits(
            nameof(TrainingSettings.ThresholdPercent),
            settings.ThresholdPercent,
            MinThresholdPercent,
            MaxThresholdPercent);
        CheckStages(settings, stages);
    }

    private static void CheckStages(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        var expected = settings.LargestMap / SideStep;
        if (stages.Count != expected)
        {
            throw Invalid(
                nameof(StartTrainingCommand.Stages),
                $"has {stages.Count} stages, but the largest map {settings.LargestMap} needs {expected}");
        }

        for (var index = 0; index < stages.Count; index++)
        {
            var stage = stages[index];
            var prefix = $"{nameof(StartTrainingCommand.Stages)}[{index}].";
            var side = (index + 1) * SideStep;
            if (stage.Side != side)
            {
                throw Invalid(prefix + nameof(stage.Side), $"is {stage.Side}, but must be {side}");
            }

            CheckLimits(prefix + nameof(stage.Episodes), stage.Episodes, MinEpisodes, MaxEpisodes);
            CheckLimits(prefix + nameof(stage.MaxTurns), stage.MaxTurns, MinTurns, MaxTurns);
            var steps = stage.MaxTurns * settings.ActorSpeed;
            if (steps > MaxEpisodeSteps)
            {
                throw Invalid(
                    prefix + nameof(stage.MaxTurns),
                    $"x the speed is {steps} steps, but at most {MaxEpisodeSteps} are possible");
            }
        }
    }

    private static void CheckReward(string setting, decimal value, decimal min, decimal max)
    {
        if (value < min || value > max)
        {
            throw Invalid(setting, FormattableString.Invariant($"is {value}, but must be from {min} to {max}"));
        }

        if (decimal.Round(value, MaxRewardDecimals) != value)
        {
            throw Invalid(
                setting, FormattableString.Invariant($"is {value}, but can have at most {MaxRewardDecimals} decimals"));
        }
    }

    private static void CheckLimits(string setting, int value, int min, int max) =>
        EpisodeSetupValidator.CheckLimits(setting, value, min, max);

    private static InvalidEpisodeSetupException Invalid(string setting, string problem) =>
        new(setting, $"{setting} {problem}.");
}
