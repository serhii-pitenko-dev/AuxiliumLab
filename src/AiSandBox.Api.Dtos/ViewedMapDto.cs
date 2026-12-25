namespace AiSandBox.Api.Dtos;

/// <summary>
/// The map after a step of a live run or a recording: what a <see cref="MapDto"/> has, and what the actor sees.
/// </summary>
/// <param name="Visible">
/// The cells that the actor sees on this map, as in <see cref="ViewedStepDto"/>. Null: the whole map.
/// </param>
/// <param name="Explored">
/// All cells that the actor has seen from the initial state up to this map, the visible ones included, in runs like them. Null:
/// the whole map is visible.
/// </param>
public sealed record ViewedMapDto(
    int Width,
    int Height,
    IReadOnlyList<MapObjectDto> Objects,
    IReadOnlyList<CellRunDto>? Visible,
    IReadOnlyList<CellRunDto>? Explored);
