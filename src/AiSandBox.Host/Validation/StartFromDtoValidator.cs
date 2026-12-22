using AiSandBox.Api.Dtos;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Whether the series, the recording and the step exist is a question for Simulation.</summary>
internal sealed class StartFromDtoValidator : AbstractValidator<StartFromDto>
{
    public StartFromDtoValidator()
    {
        RuleFor(dto => dto.SeriesId).NotNull();
        RuleFor(dto => dto.Episode).NotNull();
        RuleFor(dto => dto.Step).NotNull().GreaterThanOrEqualTo(0);
    }
}
