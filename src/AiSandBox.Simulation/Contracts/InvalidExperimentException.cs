using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>An experiment cannot be started like this.</summary>
/// <param name="errors">At least one, and at most one for a setting.</param>
/// <param name="varyingSettings">Those of the command: an error of one of them belongs to its values in the variants.</param>
public sealed class InvalidExperimentException(
    IReadOnlyList<ExperimentError> errors, IReadOnlyList<VaryingSetting> varyingSettings)
    : AppException(ErrorCodes.InvalidEpisodeSetup, string.Join(' ', errors.Select(Describe)))
{
    public IReadOnlyList<ExperimentError> Errors { get; } = errors;

    /// <summary>In the order of the command.</summary>
    public IReadOnlyList<VaryingSetting> VaryingSettings { get; } = varyingSettings;

    private static string Describe(ExperimentError error) => error.Variants.Count == 0
        ? error.Message
        : $"Variants {string.Join(", ", error.Variants)}: {error.Message}";
}

/// <param name="Setting">
/// The name of a property as in <see cref="InvalidEpisodeSetupException.Setting"/>, or of <see cref="StartExperimentCommand"/>.
/// </param>
/// <param name="Message">When the variants have different ones, all of them in the order of the variants.</param>
/// <param name="Variants">The numbers of those that have the error, from 1. Empty: it is not one of single variants.</param>
public sealed record ExperimentError(string Setting, string Message, IReadOnlyList<int> Variants);
