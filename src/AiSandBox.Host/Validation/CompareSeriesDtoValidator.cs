using AiSandBox.Api.Dtos;
using AiSandBox.Statistics.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class CompareSeriesDtoValidator : AbstractValidator<CompareSeriesDto>
{
    public CompareSeriesDtoValidator()
    {
        RuleFor(dto => dto.SeriesId)
            .Must(ids => ids is { Count: >= StatisticsLimits.MinSeries and <= StatisticsLimits.MaxSeries })
            .WithMessage($"Must be given {StatisticsLimits.MinSeries} to {StatisticsLimits.MaxSeries} times.");
        RuleFor(dto => dto.SeriesId)
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count)
            .WithMessage("Must not have the same id twice.");
    }
}
