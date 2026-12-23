using AiSandBox.Api.Dtos;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Whether the step exists is a question for Simulation.</summary>
internal sealed class MapAfterStepDtoValidator : AbstractValidator<MapAfterStepDto>
{
    public MapAfterStepDtoValidator() => RuleFor(dto => dto.Step).NotNull().GreaterThanOrEqualTo(0);
}
