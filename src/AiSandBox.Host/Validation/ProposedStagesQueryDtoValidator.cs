using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class ProposedStagesQueryDtoValidator : AbstractValidator<ProposedStagesQueryDto>
{
    public ProposedStagesQueryDtoValidator()
    {
        RuleFor(dto => dto.Width).NotNull().InclusiveBetween(TrainingLimits.MinWidth, TrainingLimits.MaxWidth);
        RuleFor(dto => dto.Height).NotNull().InclusiveBetween(TrainingLimits.MinHeight, TrainingLimits.MaxHeight);
        RuleFor(dto => dto.ActorSpeed)
            .NotNull()
            .InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
    }
}
