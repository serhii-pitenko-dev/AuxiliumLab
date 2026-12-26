namespace AiSandBox.Api.Dtos;

/// <summary>The series whose figures are asked for.</summary>
public sealed record CompareSeriesDto
{
    /// <summary>1 to 30 different ids. No default value: MVC does not fill a list that is read-only and already there.</summary>
    public IReadOnlyList<long>? SeriesId { get; init; }
}
