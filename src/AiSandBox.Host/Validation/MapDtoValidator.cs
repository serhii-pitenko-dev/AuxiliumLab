using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using FluentValidation;

namespace AiSandBox.Host.Validation;

/// <summary>
/// Only that the map is complete and can be mapped. Whether an episode can start from it is decided by the rules of
/// Simulation.
/// </summary>
internal sealed class MapDtoValidator : AbstractValidator<MapDto>
{
    /// <summary>The cells of the largest grid: in a valid map no two objects share one.</summary>
    private const int MaxObjects = EpisodeLimits.MaxWidth * EpisodeLimits.MaxHeight;

    // Host collects every error, so without a limit a small body could ask for millions of them. A list that is too long
    // is one error, and of the others only the first damaged object is named, with all its errors.
    public MapDtoValidator()
    {
        RuleFor(dto => dto.Width).NotNull();
        RuleFor(dto => dto.Height).NotNull();
        RuleFor(dto => dto.Objects)
            .NotNull()
            .Must(objects => objects is null or { Count: <= MaxObjects })
            .WithMessage($"Must have at most {MaxObjects} objects.");
        RuleForEach(dto => dto.Objects)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .SetValidator(new MapObjectDtoValidator()!)
            .When(dto => dto.Objects is { Count: <= MaxObjects });
    }

    private sealed class MapObjectDtoValidator : AbstractValidator<MapObjectDto>
    {
        public MapObjectDtoValidator()
        {
            RuleFor(dto => dto.Id).NotNull();
            RuleFor(dto => dto.Kind).NotNull().IsEnumName(typeof(GridObjectKind), caseSensitive: false);

            // The saved format of ready maps does not know enemies yet.
            RuleFor(dto => dto.Kind)
                .Must(kind => !string.Equals(kind, nameof(GridObjectKind.Enemy), StringComparison.OrdinalIgnoreCase))
                .WithMessage("Enemies are not possible yet.");
            RuleFor(dto => dto.X).NotNull();
            RuleFor(dto => dto.Y).NotNull();
        }
    }
}
