namespace AiSandBox.Api.Dtos;

/// <summary>
/// The map after a step of a live run or a recording: what a <see cref="MapDto"/> has, and what the actors see.
/// </summary>
/// <param name="Visible">
/// The cells that the hero sees on this map, as in <see cref="ViewedStepDto"/>. Null: the whole map.
/// </param>
/// <param name="Explored">
/// All cells that the hero has seen from the initial state up to this map, the visible ones included, in runs like them. Null:
/// the whole map is visible.
/// </param>
/// <param name="EnemyView">Null when there are no enemies.</param>
/// <param name="Actors">The same in every answer: the hero first, then the enemies by their numbers.</param>
public sealed record ViewedMapDto(
    int Width,
    int Height,
    IReadOnlyList<MapObjectDto> Objects,
    IReadOnlyList<CellRunDto>? Visible,
    IReadOnlyList<CellRunDto>? Explored,
    EnemyViewDto? EnemyView,
    IReadOnlyList<ViewedActorDto> Actors);
