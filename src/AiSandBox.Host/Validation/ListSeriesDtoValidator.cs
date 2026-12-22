using AiSandBox.Api.Dtos;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class ListSeriesDtoValidator : AbstractValidator<ListSeriesDto>
{
    public ListSeriesDtoValidator()
    {
        RuleFor(dto => dto.Skip).GreaterThanOrEqualTo(0);
        RuleFor(dto => dto.Take).InclusiveBetween(ListSeriesDto.MinTake, ListSeriesDto.MaxTake);
    }
}
