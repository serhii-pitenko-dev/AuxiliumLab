using AiSandBox.Api.Dtos;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>A number above the last one is no error: then there is nothing new.</summary>
internal sealed class TrainingPointsQueryDtoValidator : AbstractValidator<TrainingPointsQueryDto>
{
    public TrainingPointsQueryDtoValidator() => RuleFor(dto => dto.After).GreaterThanOrEqualTo(0);
}
