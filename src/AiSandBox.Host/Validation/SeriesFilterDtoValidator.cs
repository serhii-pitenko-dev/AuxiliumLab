using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class SeriesFilterDtoValidator : AbstractValidator<SeriesFilterDto>
{
    // The rule accepts null: an omitted condition does not count.
    public SeriesFilterDtoValidator() =>
        RuleFor(dto => dto.Origin).IsEnumName(typeof(SeriesOrigin), caseSensitive: false);
}
