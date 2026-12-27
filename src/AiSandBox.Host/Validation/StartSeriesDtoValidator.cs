using System.Linq.Expressions;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

internal sealed class StartSeriesDtoValidator : EpisodeSettingsValidator<StartSeriesDto>
{
    private const string OneSource = "Must be omitted: the maps can have only one source.";

    // The range rules accept null: an omitted setting gets its default.
    public StartSeriesDtoValidator(ProcessorCount processors)
    {
        RuleFor(dto => dto.Episodes).NotNull().InclusiveBetween(SeriesLimits.MinEpisodes, SeriesLimits.MaxEpisodes);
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

            // Also 0: the number of the enemies is that of the map.
            When(dto => dto.Enemies is not null, () =>
            {
                MustBeOmitted(dto => dto.Enemies!.Way);
                MustBeOmitted(dto => dto.Enemies!.Value);
                MustBeOmitted(dto => dto.Enemies!.Count);
                MustBeOmitted(dto => dto.Enemies!.Distance);
            });
        });
        When(dto => dto.StartFrom is not null, () => MustBeOmitted(dto => dto.Map));
    }

    private void MustBeOmitted<T>(Expression<Func<StartSeriesDto, T>> value) =>
        RuleFor(value).Null().WithMessage(OneSource);
}
