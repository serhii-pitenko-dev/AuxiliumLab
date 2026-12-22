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
    public MapDtoValidator()
    {
        RuleFor(dto => dto.Width).NotNull();
        RuleFor(dto => dto.Height).NotNull();
        RuleFor(dto => dto.Objects).NotNull();
        RuleForEach(dto => dto.Objects).NotNull().SetValidator(new MapObjectDtoValidator()!);
    }

    private sealed class MapObjectDtoValidator : AbstractValidator<MapObjectDto>
    {
        public MapObjectDtoValidator()
        {
            RuleFor(dto => dto.Id).NotNull();
            RuleFor(dto => dto.Kind).NotNull().IsEnumName(typeof(GridObjectKind), caseSensitive: false);
            RuleFor(dto => dto.X).NotNull();
            RuleFor(dto => dto.Y).NotNull();
        }
    }
}
