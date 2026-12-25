using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Whether the name is free is a question for Simulation.</summary>
internal sealed class SavePresetDtoValidator : EpisodeSettingsValidator<SavePresetDto>
{
    public SavePresetDtoValidator() =>
        RuleFor(dto => dto.Name).NotNull().MustBeAName(PresetLimits.MinNameLength, PresetLimits.MaxNameLength);
}
