using System.Linq.Expressions;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class StartSeriesDtoValidator : AbstractValidator<StartSeriesDto>
{
    private const string OneSource = "Must be omitted: the maps can have only one source.";

    // The range rules accept null: an omitted setting gets its default.
    public StartSeriesDtoValidator(ProcessorCount processors)
    {
        RuleFor(dto => dto.Episodes).NotNull().InclusiveBetween(SeriesLimits.MinEpisodes, SeriesLimits.MaxEpisodes);
        RuleFor(dto => dto.Width).InclusiveBetween(EpisodeLimits.MinWidth, EpisodeLimits.MaxWidth);
        RuleFor(dto => dto.Height).InclusiveBetween(EpisodeLimits.MinHeight, EpisodeLimits.MaxHeight);
        RuleFor(dto => dto.BlockSharePercent)
            .InclusiveBetween(EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent);
        RuleFor(dto => dto.MaxTurns).InclusiveBetween(EpisodeLimits.MinTurns, EpisodeLimits.MaxTurns);
        RuleFor(dto => dto.ActorSpeed).InclusiveBetween(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed);
        RuleFor(dto => dto.Brain).IsEnumName(typeof(BrainKind), caseSensitive: false);
        RuleFor(dto => dto.Threads).InclusiveBetween(SeriesLimits.MinThreads, processors.Value);
        RuleFor(dto => dto.Recording!).SetValidator(new RecordingSettingsDtoValidator());
        RuleFor(dto => dto.StartFrom!).SetValidator(new StartFromDtoValidator());
        RuleFor(dto => dto.Map!).SetValidator(new MapDtoValidator());

        // What the request has, before defaults are filled in: a value equal to the default is a second source too.
        When(dto => dto.StartFrom is not null || dto.Map is not null, () =>
        {
            MustBeOmitted(dto => dto.Width);
            MustBeOmitted(dto => dto.Height);
            MustBeOmitted(dto => dto.BlockSharePercent);
        });
        When(dto => dto.StartFrom is not null, () => MustBeOmitted(dto => dto.Map));
    }

    private void MustBeOmitted<T>(Expression<Func<StartSeriesDto, T>> value) =>
        RuleFor(value).Null().WithMessage(OneSource);
}
