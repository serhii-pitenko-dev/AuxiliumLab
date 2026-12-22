using AiSandBox.Api.Dtos;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class PageDtoValidator : AbstractValidator<PageDto>
{
    public PageDtoValidator()
    {
        RuleFor(dto => dto.Skip).GreaterThanOrEqualTo(0);
        RuleFor(dto => dto.Take).InclusiveBetween(PageDto.MinTake, PageDto.MaxTake);
    }
}
