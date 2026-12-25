namespace AiSandBox.Api.Dtos;

/// <summary>
/// A step of a live run or a recording with everything that is needed to show it, also backwards, without the steps before
/// it.
/// </summary>
/// <param name="Number">1, 2, 3...</param>
/// <param name="Turn">From 1.</param>
/// <param name="Actor">The id of the actor.</param>
/// <param name="ActorPosition">The cell of the actor before the step.</param>
/// <param name="Action">up, down, left, right, up-left, up-right, down-left, down-right or stay.</param>
/// <param name="Result">moved, blocked or stayed.</param>
/// <param name="Changes">Empty when nothing has moved.</param>
/// <param name="Visible">
/// The cells that the actor sees after the step, by <see cref="CellRunDto.Y"/> and <see cref="CellRunDto.From"/>, in runs that
/// are as long as possible. Null: the whole map.
/// </param>
/// <param name="NewlySeen">
/// Those of the visible cells that the actor has not seen before in the episode, in runs like them, empty when there is none.
/// Null: the whole map is visible.
/// </param>
public sealed record ViewedStepDto(
    int Number,
    int Turn,
    int Actor,
    PositionDto ActorPosition,
    string Action,
    string Result,
    IReadOnlyList<ObjectShiftDto> Changes,
    IReadOnlyList<CellRunDto>? Visible = null,
    IReadOnlyList<CellRunDto>? NewlySeen = null);
