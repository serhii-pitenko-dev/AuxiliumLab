namespace AiSandBox.Api.Dtos;

/// <summary>A row of a list, only with what names it: for choosing rows on all pages at one moment.</summary>
/// <param name="Id">Of the series or training. Of a recording the number of its episode.</param>
/// <param name="Name">Of a training. Null: the others have none.</param>
/// <param name="State">Of the series or training. Null for a recording.</param>
public sealed record ListedRowDto(long Id, string? Name, string? State);
