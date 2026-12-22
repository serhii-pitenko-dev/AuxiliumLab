namespace AiSandBox.Api.Dtos;

/// <summary>The object with this id is now at this cell.</summary>
public sealed record ObjectChangeDto(int Id, int X, int Y);
