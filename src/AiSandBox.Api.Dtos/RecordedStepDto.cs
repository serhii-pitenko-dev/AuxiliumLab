namespace AiSandBox.Api.Dtos;

/// <param name="Number">1, 2, 3... over the steps of all actors.</param>
/// <param name="Turn">From 1.</param>
/// <param name="Actor">The id of the actor.</param>
/// <param name="Action">up, down, left, right, up-left, up-right, down-left, down-right or stay.</param>
/// <param name="Result">moved, blocked or stayed.</param>
/// <param name="Changes">The objects that are in another cell now. Empty when nothing moved.</param>
/// <param name="Probabilities">
/// Those from which the action was drawn, in whole percents: up, down, left, right, stay, up-left, up-right, down-left, down-right.
/// Their sum can differ a little from 100. Null: the actor has no trained model, or they were not recorded.
/// </param>
public sealed record RecordedStepDto(
    int Number,
    int Turn,
    int Actor,
    string Action,
    string Result,
    IReadOnlyList<ObjectChangeDto> Changes,
    int[]? Probabilities = null);
