namespace AiSandBox.Api.Dtos;

/// <summary>A part of a list.</summary>
/// <param name="Items">In the order of the list.</param>
/// <param name="Total">The number of all items of the list with the same filters, from the same moment.</param>
public sealed record PagedListDto<T>(IReadOnlyList<T> Items, int Total);
