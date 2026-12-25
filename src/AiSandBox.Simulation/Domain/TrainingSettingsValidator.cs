using AiSandBox.Simulation.Contracts;
using static AiSandBox.Simulation.Contracts.TrainingLimits;

namespace AiSandBox.Simulation.Domain;

/// <summary>Checks <see cref="TrainingLimits"/>.</summary>
internal static class TrainingSettingsValidator
{
    /// <summary>What all stages have in common.</summary>
    /// <exception cref="InvalidEpisodeSetupException">A setting is not valid.</exception>
    public static void CheckCommon(TrainingSettings settings)
    {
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
    }

    /// <param name="settings">Valid ones.</param>
    /// <param name="stages">In their order.</param>
    /// <exception cref="InvalidEpisodeSetupException">The number of stages or one of them is not valid.</exception>
    public static void CheckStages(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages)
    {
        if (stages.Count is < MinStages or > MaxStages)
        {
            throw Invalid(
                nameof(StartTrainingCommand.Stages),
                $"has {stages.Count} stages, but must have from {MinStages} to {MaxStages}");
        }

        for (var index = 0; index < stages.Count; index++)
        {
            var stage = stages[index];
            CheckLimits(GetPath(index, nameof(stage.Width)), stage.Width, MinWidth, MaxWidth);
            CheckLimits(GetPath(index, nameof(stage.Height)), stage.Height, MinHeight, MaxHeight);
            CheckLimits(GetPath(index, nameof(stage.Episodes)), stage.Episodes, MinEpisodes, MaxEpisodes);
            CheckLimits(GetPath(index, nameof(stage.MaxTurns)), stage.MaxTurns, MinTurns, MaxTurns);
        }

        for (var index = 0; index < stages.Count; index++)
        {
            var steps = stages[index].MaxTurns * settings.ActorSpeed;
            if (steps > MaxEpisodeSteps)
            {
                throw Invalid(
                    GetPath(index, nameof(TrainingStageSettings.MaxTurns)),
                    $"x the speed is {steps} steps, but at most {MaxEpisodeSteps} are possible");
            }
        }
    }

    private static string GetPath(int index, string setting) => $"{nameof(StartTrainingCommand.Stages)}[{index}].{setting}";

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
