using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Experiments;

/// <summary>The values of an experiment in words.</summary>
internal static class ExperimentTexts
{
    /// <summary>Under the table of the variants.</summary>
    public const string ChanceRemark = "One training per variant: a small difference can also be chance.";

    /// <summary><c>Running, 2 of 3 ended, 1 failed, 1 deleted</c>: ended are those of the variants that are still there.</summary>
    public static string GetStatus(ExperimentStatusDto status)
    {
        List<string> parts = [status.State, $"{status.Ended} of {status.Left} ended"];
        if (status.Failed > 0)
        {
            parts.Add($"{status.Failed} failed");
        }

        if (status.Deleted > 0)
        {
            parts.Add($"{status.Deleted} deleted");
        }

        return string.Join(", ", parts);
    }

    /// <summary>The labels of the settings that vary. Not with commas between them: some labels have one.</summary>
    public static string GetVaryingSettings(IReadOnlyList<string> settings) =>
        string.Join("; ", settings.Select(SettingTexts.GetVaryingLabel));

    /// <summary><c>Running, stage 2 of 3</c>, before the first stage and between two stages only <c>Running</c>.</summary>
    public static string GetState(TrainingDto training) => TrainingTexts.GetCurrentStage(training) is { } stage
        ? $"{training.State}, stage {stage.Number} of {training.Stages.Count}"
        : training.State;

    /// <summary>The finished stages: <c>3 of 3</c>, or <c>2 of 3, ended early</c> when a completed training has skipped some.</summary>
    public static string GetStages(TrainingDto training)
    {
        var finished = training.Stages.Count(TrainingTexts.IsFinished);
        var isEarly = training.State == TrainingStates.Completed && finished < training.Stages.Count;
        return $"{finished} of {training.Stages.Count}{(isEarly ? ", ended early" : "")}";
    }

    /// <summary><c>Variant 2 was deleted.</c> Null when all are there.</summary>
    public static string? GetGap(ExperimentDto experiment)
    {
        int[] deleted =
            [.. Enumerable.Range(1, experiment.Status.Variants).Except(experiment.Variants.Select(variant => variant.Variant))];
        return deleted is [] ? null : $"{VariantTexts.GetNames(deleted)} {(deleted.Length == 1 ? "was" : "were")} deleted.";
    }

    /// <summary>Null when the variants that are left have played the same game.</summary>
    public static string? GetConditionsRemark(ExperimentDto experiment) =>
        ExperimentTable.GetDifferentConditions(experiment) is [_, ..] settings
            ? "The variants have played under different conditions, so a better success can also come from an easier game: "
                + $"{GetVaryingSettings(settings)}."
            : null;

    /// <summary>Why there is nothing to show in the charts. Null when a variant has points.</summary>
    public static string? GetReasonForNoCharts(ExperimentDto experiment) =>
        experiment.Variants.Any(variant => variant.Training.Points > 0) ? null
        : TrainingChoice.GetReason(
            0, experiment.Status.State == ExperimentStates.Ended ? TrainingStates.Completed : TrainingStates.Running);

    /// <summary>
    /// What all variants have in common, except the stages. They are read from a variant that is left. The vision radius of a side whose
    /// brain varies belongs to the variants without a model.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> GetCommonSettings(ExperimentDto experiment, TimeZoneInfo zone)
    {
        var training = experiment.Variants[0].Training;
        List<(string Label, string Value)> lines = [(SettingTexts.Learns.Label, NameTexts.GetMode(training.Learns))];
        foreach (var setting in SavedSettings.GetMeaningful(training).Except(experiment.VaryingSettings))
        {
            var label = setting == VaryingSettings.ThresholdPercent
                ? TrainingTexts.GetThresholdLabel([.. training.Sides.Select(side => side.Side)])
                : SettingTexts.GetVaryingLabel(setting);
            var brain = setting switch
            {
                VaryingSettings.VisionRadius => VaryingSettings.ActorBrain,
                VaryingSettings.EnemyVisionRadius => VaryingSettings.EnemyBrain,
                _ => null,
            };
            if (brain is null || !experiment.VaryingSettings.Contains(brain))
            {
                lines.Add((label, SavedSettings.GetText(training, setting)));
            }
            else if (FindWithoutModel(experiment, VaryingField.Of(brain).Side!) is { } other)
            {
                lines.Add((label, $"{SavedSettings.GetText(other, setting)}, without a model"));
            }
        }

        if (!training.Stages.Any(stage => stage.WithEnemies))
        {
            lines.Add(("Enemies", "none"));
        }

        lines.Add(("Seed", training.Seed.ToString(Format.Culture)));
        lines.Add(("Created", Format.LocalTime(experiment.Created, zone)));
        return lines;
    }

    /// <summary>The first variant in which this side plays with a simple brain. Null: all that are left have a model.</summary>
    public static TrainingDto? FindWithoutModel(ExperimentDto experiment, string side) => experiment.Variants
        .Select(variant => variant.Training)
        .FirstOrDefault(training => SavedSettings.GetBrain(training, side) is { ModelId: null });

    /// <summary>The number of enemies of a stage: one text when all variants have the same, otherwise <c>3 to 9</c>.</summary>
    /// <param name="index">Of the stage, from 0.</param>
    public static string GetEnemyCount(ExperimentDto experiment, int index) =>
        GetRange(experiment, index, stage => stage.EnemyCount) is { IsOne: false } range
            ? Show(range)
            : TrainingTexts.GetEnemyCount(experiment.Variants[0].Training.Stages[index]);

    /// <summary>The same for what follows from the settings, for example the games at the same time.</summary>
    public static string GetStageValue(ExperimentDto experiment, int index, Func<TrainingStageDto, int?> get) =>
        GetRange(experiment, index, get) is { } range ? Show(range) : Format.None;

    /// <summary>What <em>Stop experiment</em> does with every variant, as far as the page knows now.</summary>
    public static string GetStopQuestion(ExperimentDto experiment)
    {
        var groups = experiment.Variants.ToLookup(
            variant => variant.Training.State is TrainingStates.Completed or TrainingStates.Failed, variant => variant.Variant);
        List<string> sentences = [$"Stop experiment {experiment.Name}?"];
        if (groups[false].ToList() is [_, ..] open)
        {
            sentences.Add(open.Count == 1
                ? $"{VariantTexts.GetNames(open)} waits or runs and will be deleted with all its data and models."
                : $"{VariantTexts.GetNames(open)} wait or run and will be deleted with all their data and models.");
        }

        sentences.Add(groups[true].ToList() is [_, ..] ended
            ? $"{VariantTexts.GetNames(ended)} {(ended.Count == 1 ? "has ended and is" : "have ended and are")} kept."
            : "No variant has ended, so nothing would be left and the experiment would be deleted too.");
        sentences.Add("A variant that ends by itself until then is kept too. This cannot be undone.");
        return string.Join(' ', sentences);
    }

    public static string GetDeleteQuestion(ExperimentDto experiment) =>
        $"Delete experiment {experiment.Name}? It will be deleted with "
        + (experiment.Variants.Count == 1
            ? "its training, the data and models of it. "
            : $"all its {experiment.Variants.Count} trainings, their data and models. ")
        + "When something still uses one of the models, nothing is deleted. This cannot be undone.";

    private static ValueRange<int>? GetRange(ExperimentDto experiment, int index, Func<TrainingStageDto, int?> get) =>
        ValueRange.Of(experiment.Variants.Select(variant => get(variant.Training.Stages[index])));

    private static string Show(ValueRange<int> range) => range.ToText(number => Format.Count(number));
}
