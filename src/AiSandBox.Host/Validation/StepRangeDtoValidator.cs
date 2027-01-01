using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>Steps that do not exist are no error. Whether the episode has the actor is checked by Simulation.</summary>
internal sealed class StepRangeDtoValidator : AbstractValidator<StepRangeDto>
{
    // The rules accept null: an omitted value gets its default.
    public StepRangeDtoValidator()
    {
        RuleFor(dto => dto.From).GreaterThanOrEqualTo(StepLimits.MinFrom);
        RuleFor(dto => dto.Before).GreaterThanOrEqualTo(StepLimits.MinFrom);
        RuleFor(dto => dto.Before)
            .Null()
            .When(dto => dto.From is not null)
            .WithMessage("Must be omitted together with from.");
        RuleFor(dto => dto.Actor)
            .Must(actor => actor is null || StepMapping.FindActorId(actor) is not null)
            .WithMessage($"Must be {StepRangeDto.Hero}, the id of an actor or omitted.");
        RuleFor(dto => dto.Take).InclusiveBetween(StepLimits.MinTake, StepLimits.MaxTake);
    }
}
