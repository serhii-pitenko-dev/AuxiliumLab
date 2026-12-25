using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class RenameTrainingDtoValidator : AbstractValidator<RenameTrainingDto>
{
    public RenameTrainingDtoValidator() => RuleFor(dto => dto.Name)
        .NotNull()
        .MustBeAName(TrainingLimits.MinNameLength, TrainingLimits.MaxNameLength);
}
