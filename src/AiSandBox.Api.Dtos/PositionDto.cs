namespace AiSandBox.Api.Dtos;

/// <summary>A cell. X grows from left to right, Y from bottom to top, both from 0.</summary>
public sealed record PositionDto(int X, int Y);
