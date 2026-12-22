namespace AiSandBox.Api.Dtos;

public sealed record ResumeSeriesDto
{
    /// <summary>Episodes at the same time. Omitted: the series keeps its number.</summary>
    public int? Threads { get; init; }
}
