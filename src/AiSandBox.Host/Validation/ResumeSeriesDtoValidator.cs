using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class ResumeSeriesDtoValidator : AbstractValidator<ResumeSeriesDto>
{
    public ResumeSeriesDtoValidator(ProcessorCount processors) =>
        RuleFor(dto => dto.Threads).InclusiveBetween(SeriesLimits.MinThreads, processors.Value);
}
