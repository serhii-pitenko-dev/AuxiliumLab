namespace AiSandBox.Api.Dtos;

/// <param name="Number">1, 2, 3... over the steps of all actors.</param>
/// <param name="Turn">From 1.</param>
/// <param name="Actor">The id of the actor.</param>
/// <param name="Action">up, down, left, right, up-left, up-right, down-left, down-right or stay.</param>
/// <param name="Result">moved, blocked or stayed.</param>
/// <param name="Changes">The objects that are in another cell now. Empty when nothing moved.</param>
public sealed record RecordedStepDto(
    int Number, int Turn, int Actor, string Action, string Result, IReadOnlyList<ObjectChangeDto> Changes);
