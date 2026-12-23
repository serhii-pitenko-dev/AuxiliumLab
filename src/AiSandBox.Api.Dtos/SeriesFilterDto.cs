namespace AiSandBox.Api.Dtos;

/// <summary>Which series a list has. A series must meet all given conditions.</summary>
public sealed record SeriesFilterDto
{
    /// <summary>LiveRun: made by saving a live run. Series: all others. Null: any.</summary>
    public string? Origin { get; init; }

    /// <summary>True: only series that are Running, Queued or Interrupted. Otherwise in any state.</summary>
    public bool? Unfinished { get; init; }
}
