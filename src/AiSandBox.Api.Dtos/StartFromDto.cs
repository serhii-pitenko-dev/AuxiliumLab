namespace AiSandBox.Api.Dtos;

/// <summary>A step of a recording. Every value is required.</summary>
public sealed record StartFromDto
{
    public long? SeriesId { get; init; }

    /// <summary>The number of the episode.</summary>
    public int? Episode { get; init; }

    /// <summary>0 is the initial state of the episode.</summary>
    public int? Step { get; init; }
}
