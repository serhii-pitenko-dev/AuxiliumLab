namespace AiSandBox.Api.Dtos;

/// <summary>
/// A step of a live run or a recording with everything that is needed to show it, also backwards, without the steps before
/// it.
/// </summary>
/// <param name="Number">1, 2, 3... over the steps of all actors.</param>
/// <param name="Turn">From 1.</param>
/// <param name="Actor">The id of the actor that has made the step: the hero or an enemy.</param>
/// <param name="ActorPosition">The cell of this actor before the step.</param>
/// <param name="Action">up, down, left, right, up-left, up-right, down-left, down-right or stay.</param>
/// <param name="Result">moved, blocked or stayed.</param>
/// <param name="Changes">Empty when nothing has moved.</param>
/// <param name="Visible">
/// The cells that the hero sees after the step, whoever has made it, by <see cref="CellRunDto.Y"/> and <see cref="CellRunDto.From"/>, in runs that
/// are as long as possible. Null: the whole map.
/// </param>
/// <param name="NewlySeen">
/// Those of the visible cells that the hero has not seen before in the episode, in runs like them, empty when there is none and
/// after every step of an enemy.
/// Null: the whole map is visible.
/// </param>
/// <param name="EnemyView">What the enemies see after the step. Null when there are no enemies.</param>
/// <param name="Probabilities">
/// Those from which the action was drawn, in whole percents: up, down, left, right, stay, up-left, up-right, down-left, down-right.
/// Their sum can differ a little from 100. Null: the actor has no trained model, or they were not recorded.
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
    IReadOnlyList<CellRunDto>? NewlySeen = null,
    EnemyViewDto? EnemyView = null,
    int[]? Probabilities = null);
