using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Steps that do not exist are no error.</summary>
internal sealed class StepRangeDtoValidator : AbstractValidator<StepRangeDto>
{
    // The rules accept null: an omitted value gets its default.
    public StepRangeDtoValidator()
    {
        RuleFor(dto => dto.From).GreaterThanOrEqualTo(StepLimits.MinFrom);
        RuleFor(dto => dto.Take).InclusiveBetween(StepLimits.MinTake, StepLimits.MaxTake);
    }
}
