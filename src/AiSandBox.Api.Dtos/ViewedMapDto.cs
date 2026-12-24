namespace AiSandBox.Api.Dtos;

/// <summary>
/// The map after a step of a live run or a recording: what a <see cref="MapDto"/> has, and what the actor sees.
/// </summary>
/// <param name="Visible">
/// The cells that the actor sees on this map, as in <see cref="ViewedStepDto"/>. Null: the whole map.
/// </param>
public sealed record ViewedMapDto(
    int Width,
    int Height,
    IReadOnlyList<MapObjectDto> Objects,
    IReadOnlyList<CellRunDto>? Visible);
