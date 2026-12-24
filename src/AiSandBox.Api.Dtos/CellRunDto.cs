namespace AiSandBox.Api.Dtos;

/// <summary>Neighboring cells of the row <paramref name="Y"/>, both ends included.</summary>
/// <param name="From">The X of the first cell.</param>
/// <param name="To">The X of the last cell.</param>
public readonly record struct CellRunDto(int Y, int From, int To);
