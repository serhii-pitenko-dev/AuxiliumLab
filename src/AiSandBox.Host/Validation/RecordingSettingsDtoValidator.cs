using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Names the same field as Simulation does when two values contradict each other.</summary>
internal sealed class RecordingSettingsDtoValidator : AbstractValidator<RecordingSettingsDto>
{
    // The rules accept null: an omitted condition does not count.
    public RecordingSettingsDtoValidator()
    {
        RuleFor(dto => dto.Outcome).IsEnumName(typeof(EpisodeOutcome), caseSensitive: false);

        // No request can have enemies yet.
        RuleFor(dto => dto.Outcome)
            .Must(outcome => !string.Equals(outcome, nameof(EpisodeOutcome.Caught), StringComparison.OrdinalIgnoreCase))
            .WithMessage($"{nameof(EpisodeOutcome.Caught)} is not possible yet.");
        RuleFor(dto => dto.Outcome)
            .Must(outcome => string.Equals(outcome, nameof(EpisodeOutcome.ExitReached), StringComparison.OrdinalIgnoreCase))
            .When(dto => dto.Outcome is not null && (dto.PathFrom ?? dto.PathTo) is not null)
            .WithMessage($"With a path condition only {nameof(EpisodeOutcome.ExitReached)} is possible.");

        RuleFor(dto => dto.StepsFrom).InclusiveBetween(RecordingLimits.MinSteps, RecordingLimits.MaxSteps);
        RuleFor(dto => dto.StepsTo).InclusiveBetween(RecordingLimits.MinSteps, RecordingLimits.MaxSteps);
        RuleFor(dto => dto.StepsFrom).LessThanOrEqualTo(dto => dto.StepsTo).When(dto => dto.StepsTo is not null);

        RuleFor(dto => dto.PathFrom).InclusiveBetween(RecordingLimits.MinPath, RecordingLimits.MaxPath);
        RuleFor(dto => dto.PathTo).InclusiveBetween(RecordingLimits.MinPath, RecordingLimits.MaxPath);
        RuleFor(dto => dto.PathFrom).Must(HasFewDecimals).WithMessage(TooManyDecimals);
        RuleFor(dto => dto.PathTo).Must(HasFewDecimals).WithMessage(TooManyDecimals);
        RuleFor(dto => dto.PathFrom).LessThanOrEqualTo(dto => dto.PathTo).When(dto => dto.PathTo is not null);

        RuleFor(dto => dto.Maximum).InclusiveBetween(RecordingLimits.MinMaximum, RecordingLimits.MaxMaximum);
    }

    private static string TooManyDecimals => DecimalRules.GetMessage(RecordingLimits.PathDecimals);

    private static bool HasFewDecimals(decimal? path) => DecimalRules.HasAtMost(path, RecordingLimits.PathDecimals);
}
