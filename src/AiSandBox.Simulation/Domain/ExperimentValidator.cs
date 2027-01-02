using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>What a start of an experiment has after its check.</summary>
/// <param name="Settings">Of every variant, as they are saved, but still without the vision radius of the models.</param>
/// <param name="Stages">Of all variants.</param>
internal sealed record ValidExperiment(
    IReadOnlyList<TrainingSettings> Settings, IReadOnlyList<TrainingStageSettings> Stages);

/// <summary>
/// The rules of a new experiment: what can vary, that nothing else does, and that every variant is valid as the ordinary training
/// that it will be.
/// </summary>
internal static class ExperimentValidator
{
    /// <exception cref="InvalidExperimentException">The variants or what varies are not valid.</exception>
    /// <exception cref="InvalidEpisodeSetupException">The name or the length of the request key is not valid.</exception>
    public static ValidExperiment Check(StartExperimentCommand command)
    {
        Experiment.CheckNameAndKey(command);
        CheckNumbers(command);
        var varying = command.VaryingSettings;
        CheckEnemyValues(command);
        ForEachVariant(varying, command.Variants, variant =>
        {
            TrainingSettingsValidator.CheckCommon(variant.Settings);
            return true;
        });
        var settings = command.Variants.Select(variant => TrainingSettingsValidator.ToSaved(variant.Settings)).ToList();
        CheckIsCommon(varying, settings);
        CheckHasMeaning(varying, settings);

        // Once, so that the variants have the same ones. An error belongs to the variant that they are made from.
        var stages = command.Stages ?? ForEachVariant(
            varying,
            settings.Take(1),
            first => ProposedStages.Create(TrainingLimits.DefaultWidth, TrainingLimits.DefaultHeight, first))[0];
        ForEachVariant(varying, settings, item =>
        {
            TrainingSettingsValidator.CheckStages(item, stages);
            return true;
        });
        return new ValidExperiment(settings, stages);
    }

    /// <summary>
    /// Does the same for every variant. Of each the first error counts; those at the same setting are one error with all their
    /// variants.
    /// </summary>
    /// <param name="varying">Those of the command.</param>
    /// <param name="variants">From the first one on.</param>
    /// <param name="get">Throws an <see cref="InvalidEpisodeSetupException"/> when the variant is not valid.</param>
    /// <exception cref="InvalidExperimentException">At least one is not valid.</exception>
    public static IReadOnlyList<TResult> ForEachVariant<TVariant, TResult>(
        IReadOnlyList<VaryingSetting> varying, IEnumerable<TVariant> variants, Func<TVariant, TResult> get)
    {
        var results = new List<TResult>();
        var errors = new List<(int Variant, InvalidEpisodeSetupException Error)>();
        foreach (var (index, variant) in variants.Index())
        {
            try
            {
                results.Add(get(variant));
            }
            catch (InvalidEpisodeSetupException error)
            {
                errors.Add((index + 1, error));
            }
        }

        return errors.Count == 0
            ? results
            : throw new InvalidExperimentException(
            [
                .. errors.GroupBy(item => item.Error.Setting).Select(group => new ExperimentError(
                    group.Key,
                    string.Join(' ', group.Select(item => item.Error.Message).Distinct()),
                    [.. group.Select(item => item.Variant)])),
            ],
            varying);
    }

    private static void CheckNumbers(StartExperimentCommand command)
    {
        var varying = command.VaryingSettings;
        if (command.Variants.Count is < ExperimentLimits.MinVariants or > ExperimentLimits.MaxVariants)
        {
            throw Invalid(
                varying,
                nameof(command.Variants),
                $"has {command.Variants.Count} variants, but must have from {ExperimentLimits.MinVariants} to "
                + $"{ExperimentLimits.MaxVariants}");
        }

        if (varying.Count == 0)
        {
            throw Invalid(varying, nameof(command.VaryingSettings), "is empty, but at least one setting must vary");
        }

        foreach (var setting in varying)
        {
            if (!Enum.IsDefined(setting))
            {
                throw Invalid(varying, nameof(command.VaryingSettings), $"has the unknown setting {setting}");
            }

            if (varying.Count(other => other == setting) > 1)
            {
                throw Invalid(varying, nameof(command.VaryingSettings), $"has {setting} more than once");
            }
        }
    }

    /// <summary>Before the other checks: a variant without enemies would have other settings than those with them.</summary>
    private static void CheckEnemyValues(StartExperimentCommand command)
    {
        var varying = command.VaryingSettings;
        if (varying.Contains(VaryingSetting.EnemyValue))
        {
            ForEachVariant(varying, command.Variants, variant =>
            {
                var amount = variant.Settings.Enemies.Amount;
                var setting = EnemyRules.GetSettingOfValue(amount);
                return amount.Value > 0
                    ? true
                    : throw new InvalidEpisodeSetupException(
                        setting,
                        FormattableString.Invariant(
                            $"{setting} is {amount.Value}, but must be above 0 in every variant when it varies."));
            });
        }
    }

    private static void CheckHasMeaning(IReadOnlyList<VaryingSetting> varying, List<TrainingSettings> settings)
    {
        // Who learns and whether there are enemies are the same in all.
        var possible = VaryingSettings.GetAll(settings[0].Learns, settings[0].HasEnemies);
        foreach (var setting in varying)
        {
            var hasEffect = setting switch
            {
                VaryingSetting.VisionRadius => settings.Exists(item => item.ModelId is null),
                VaryingSetting.EnemyVisionRadius => settings.Exists(item => item.Enemies.ModelId is null),
                _ => true,
            };
            if (!possible.Contains(setting) || !hasEffect)
            {
                throw Invalid(
                    varying, nameof(StartExperimentCommand.VaryingSettings), $"has {setting}, which has no meaning in these trainings");
            }
        }
    }

    /// <summary>Everything that does not vary is the same in all variants.</summary>
    private static void CheckIsCommon(IReadOnlyList<VaryingSetting> varying, List<TrainingSettings> settings)
    {
        var common = settings.ConvertAll(item => varying.Aggregate(WithoutRadius(item), Remove));
        var others = Enumerable.Range(1, settings.Count).Where(variant => common[variant - 1] != common[0]).ToList();
        if (others.Count > 0
            || Differs(VaryingSetting.VisionRadius, item => item.ModelId, item => item.VisionRadius)
            || Differs(VaryingSetting.EnemyVisionRadius, item => item.Enemies.ModelId, item => item.Enemies.VisionRadius))
        {
            throw new InvalidExperimentException(
            [
                new ExperimentError(
                    nameof(StartExperimentCommand.Variants),
                    "Variants differ in a setting that is not one of those that vary.",
                    others),
            ],
            varying);
        }

        // That of a model follows from the model.
        bool Differs(VaryingSetting radius, Func<TrainingSettings, long?> getModel, Func<TrainingSettings, int> getRadius) =>
            !varying.Contains(radius)
            && settings.Where(item => getModel(item) is null).Select(getRadius).Distinct().Count() > 1;
    }

    private static TrainingSettings WithoutRadius(TrainingSettings settings) =>
        settings with { VisionRadius = 0, Enemies = settings.Enemies with { VisionRadius = 0 } };

    /// <summary>The settings with the same value for everybody in place of one that varies.</summary>
    private static TrainingSettings Remove(TrainingSettings settings, VaryingSetting setting)
    {
        var enemies = settings.Enemies;
        var rewards = settings.EnemyRewards;
        return setting switch
        {
            VaryingSetting.BlockSharePercent => settings with { BlockSharePercent = 0 },
            VaryingSetting.ActorSpeed => settings with { ActorSpeed = 0 },
            VaryingSetting.ActorBrain => settings with { ActorBrain = null, ModelId = null },
            VaryingSetting.ThresholdPercent => settings with { ThresholdPercent = null },
            VaryingSetting.LearningsPerPhase => settings with { LearningsPerPhase = null },
            VaryingSetting.ExitReward => settings with { ExitReward = null },
            VaryingSetting.CaughtPenalty => settings with { CaughtPenalty = null },
            VaryingSetting.Penalty => settings with { Penalty = null },
            VaryingSetting.WallPenalty => settings with { WallPenalty = null },
            VaryingSetting.EnemyValue => settings with
            {
                Enemies = enemies with { Amount = new EnemyAmount(enemies.Amount.Way, 0) },
            },
            VaryingSetting.EnemyDistance => settings with { Enemies = enemies with { Distance = 0 } },
            VaryingSetting.EnemySpeed => settings with { Enemies = enemies with { Speed = 0 } },
            VaryingSetting.EnemyBrain => settings with { Enemies = enemies with { Brain = null, ModelId = null } },
            VaryingSetting.EnemyCatchReward => settings with { EnemyRewards = rewards is null ? null : rewards with { CatchReward = 0 } },
            VaryingSetting.EnemyCatchBonus => settings with { EnemyRewards = rewards is null ? null : rewards with { CatchBonus = 0 } },
            VaryingSetting.EnemyExitPenalty => settings with { EnemyRewards = rewards is null ? null : rewards with { ExitPenalty = 0 } },
            VaryingSetting.EnemyPenalty => settings with { EnemyRewards = rewards is null ? null : rewards with { Penalty = 0 } },
            VaryingSetting.EnemyWallPenalty => settings with { EnemyRewards = rewards is null ? null : rewards with { WallPenalty = 0 } },

            // Compared on their own, see above.
            VaryingSetting.VisionRadius or VaryingSetting.EnemyVisionRadius => settings,
            _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
        };
    }

    private static InvalidExperimentException Invalid(
        IReadOnlyList<VaryingSetting> varying, string setting, string problem) =>
        new([new ExperimentError(setting, $"{setting} {problem}.", [])], varying);
}
