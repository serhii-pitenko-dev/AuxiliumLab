using AiSandBox.Api.Dtos;
using AiSandBox.Host.Validation;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Trainings;

/// <summary>Between the DTOs of the API and the contracts of Simulation.</summary>
internal static class ExperimentMapping
{
    /// <summary>The DTO must be valid.</summary>
    /// <param name="dto">The request.</param>
    /// <param name="seed">The given or the random one, for all variants.</param>
    /// <param name="requestKey">Null: always a new experiment.</param>
    public static StartExperimentCommand ToCommand(this StartExperimentDto dto, long seed, string? requestKey)
    {
        var variants = dto.ToVariants().Select(variant => variant.ToCommand(seed, requestKey: null)).ToList();
        return new StartExperimentCommand(
            [.. variants.Select(variant => new ExperimentVariant(variant.Settings, variant.UseRadiusOfModel))],
            [.. dto.Settings!.Select(row => ToSetting(row!.Setting!))],
            seed,
            // One list for all: turns and marks that were omitted are those for the first variant.
            variants[0].Stages,
            dto.Name,
            requestKey);
    }

    /// <summary>Every variant as the request of an ordinary training. The rows must be valid, the other values need not be.</summary>
    public static IReadOnlyList<StartTrainingDto> ToVariants(this StartExperimentDto dto)
    {
        var common = (dto.Training ?? new StartTrainingDto()) with { Name = null };
        return [.. Enumerable.Range(0, dto.Variants!.Value).Select(index => WithoutRadiusOfModel(
            dto.Settings!.Aggregate(common, (training, row) => Set(training, row!, index))))];
    }

    /// <summary>The name must be valid.</summary>
    public static VaryingSetting ToSetting(string name) => Enum.Parse<VaryingSetting>(name, ignoreCase: true);

    public static ExperimentDto ToDto(this ExperimentProgress experiment) => new()
    {
        Id = experiment.Id,
        Name = experiment.Name,
        VaryingSettings = ToNames(experiment.VaryingSettings),
        GameSettings = ToNames(experiment.VaryingSettings.Where(setting => setting.ChangesGame())),
        Created = experiment.Created,
        Status = ToDto(experiment.Status),
        TimeLeft = experiment.TimeLeft is { } left ? new ExperimentTimeLeftDto(left.Seconds) : null,
        Variants = [.. experiment.Variants.Select(item => new ExperimentVariantDto(item.Variant, item.Training.ToDto()))],
    };

    public static ExperimentSummaryDto ToDto(this ExperimentSummary experiment) => new()
    {
        Id = experiment.Id,
        Name = experiment.Name,
        VaryingSettings = ToNames(experiment.VaryingSettings),
        Created = experiment.Created,
        Status = ToDto(experiment.Status),
    };

    public static VariantInUseDto ToDto(this VariantInUse variant) => new(
        variant.TrainingId,
        variant.Variant,
        variant.Name,
        variant.SeriesIds,
        variant.PresetNames,
        variant.TrainingNames);

    private static ExperimentStatusDto ToDto(ExperimentStatus status) =>
        new(status.State.ToString(), status.Variants, status.Left, status.Ended, status.Failed, status.Deleted);

    private static string[] ToNames(IEnumerable<VaryingSetting> settings) => [.. settings.Select(setting => setting.ToString())];

    private static StartTrainingDto Set(StartTrainingDto training, VaryingSettingDto row, int index)
    {
        var setting = ToSetting(row.Setting!);
        return VaryingField.IsBrain(setting) ? VaryingField.SetBrain(training, setting, row.Brains![index]!)
            : row.Numbers![index] is { } number ? VaryingField.Of(setting).Set!(training, number)
            : training;
    }

    /// <summary>A common radius counts only for the variants without a model: omitted, it is the one of the model.</summary>
    private static StartTrainingDto WithoutRadiusOfModel(StartTrainingDto training) => training with
    {
        VisionRadius = BrainRules.IsTrainedModel(training.Brain) ? null : training.VisionRadius,
        Enemies = training.Enemies is { } enemies && BrainRules.IsTrainedModel(enemies.Brain)
            ? enemies with { VisionRadius = null }
            : training.Enemies,
    };
}
