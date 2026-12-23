using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Whether the name is free is a question for Simulation.</summary>
internal sealed class SavePresetDtoValidator : EpisodeSettingsValidator<SavePresetDto>
{
    public SavePresetDtoValidator()
    {
        RuleFor(dto => dto.Name).NotNull().Length(PresetLimits.MinNameLength, PresetLimits.MaxNameLength);
        RuleFor(dto => dto.Name)
            .Must(name => name is null or "" || !(char.IsWhiteSpace(name[0]) || char.IsWhiteSpace(name[^1])))
            .WithMessage("Must not begin or end with a space.");
    }
}
