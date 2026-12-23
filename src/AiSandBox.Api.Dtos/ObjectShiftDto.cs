namespace AiSandBox.Api.Dtos;

/// <summary>An object that a step has moved.</summary>
/// <param name="Id">Of the object.</param>
/// <param name="From">Its cell before the step.</param>
/// <param name="To">Its cell after the step.</param>
public sealed record ObjectShiftDto(int Id, PositionDto From, PositionDto To);
