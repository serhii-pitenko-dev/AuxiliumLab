using AiSandBox.Api.Dtos;
using AiSandBox.Host.Trainings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Validation;

/// <summary>
/// Where the error of a variant stands in the request of its experiment. One of a setting that varies stands at its value:
/// <c>Settings[row].Numbers[variant]</c> or <c>Settings[row].Brains[variant]</c>, both from 0. All others stand at the field of the
/// common training, and the text begins with the variants that have it.
/// </summary>
internal static class ExperimentErrors
{
    /// <param name="ofVariants">The errors of every variant as an ordinary training, with the paths of its request.</param>
    /// <param name="varying">The settings of the rows.</param>
    public static IEnumerable<(string Path, string Message)> Get(
        IReadOnlyList<IReadOnlyList<(string Path, string Message)>> ofVariants, IReadOnlyList<VaryingSetting> varying)
    {
        var errors = ofVariants.SelectMany((ofOne, index) => ofOne.Distinct().Select(error => (Error: error, Variant: index + 1)));
        foreach (var same in errors.GroupBy(item => item.Error, item => item.Variant))
        {
            var ((path, message), variants) = (same.Key, same.ToList());
            if (FindRow(path, varying) is { } row)
            {
                foreach (var variant in variants)
                {
                    yield return (GetPathOfValue(row, varying, variant), message);
                }
            }
            else
            {
                // One that all have is an error of the common settings.
                yield return (
                    GetPathOfTraining(path), variants.Count == ofVariants.Count ? message : AddVariants(message, variants));
            }
        }
    }

    /// <summary>What Simulation has found. Its texts always name the variants: one text can be made of those of several.</summary>
    public static IEnumerable<(string Path, string Message)> Get(InvalidExperimentException exception)
    {
        foreach (var (setting, message, variants) in exception.Errors)
        {
            var path = setting == nameof(TrainingSettings.ActorBrain) ? nameof(StartTrainingDto.Brain) : setting;
            if (setting == nameof(StartExperimentCommand.VaryingSettings))
            {
                yield return (nameof(StartExperimentDto.Settings), message);
            }
            else if (setting == nameof(StartExperimentCommand.Variants))
            {
                yield return (nameof(StartExperimentDto.Variants), AddVariants(message, variants));
            }
            else if (variants.Count > 0 && FindRow(path, exception.VaryingSettings) is { } row)
            {
                foreach (var variant in variants)
                {
                    yield return (GetPathOfValue(row, exception.VaryingSettings, variant), AddVariants(message, variants));
                }
            }
            else
            {
                yield return (GetPathOfTraining(path), AddVariants(message, variants));
            }
        }
    }

    public static string GetPathOfTraining(string path) => $"{nameof(StartExperimentDto.Training)}.{path}";

    public static string GetPathOfRow(int row) => $"{nameof(StartExperimentDto.Settings)}[{row}]";

    private static string GetPathOfValue(int row, IReadOnlyList<VaryingSetting> varying, int variant)
    {
        var values = VaryingField.IsBrain(varying[row]) ? nameof(VaryingSettingDto.Brains) : nameof(VaryingSettingDto.Numbers);
        return $"{GetPathOfRow(row)}.{values}[{variant - 1}]";
    }

    private static int? FindRow(string path, IReadOnlyList<VaryingSetting> varying)
    {
        for (var row = 0; row < varying.Count; row++)
        {
            if (VaryingField.Of(varying[row]).Common.Any(field => field.Path == path))
            {
                return row;
            }
        }

        return null;
    }

    private static string AddVariants(string message, IReadOnlyList<int> variants) => variants.Count switch
    {
        0 => message,
        1 => $"Variant {variants[0]}: {message}",
        _ => $"Variants {string.Join(", ", variants.SkipLast(1))} and {variants[^1]}: {message}",
    };
}
