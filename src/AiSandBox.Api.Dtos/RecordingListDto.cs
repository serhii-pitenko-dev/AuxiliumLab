namespace AiSandBox.Api.Dtos;

/// <summary>A page of the recordings of a series: a <see cref="PagedListDto{T}"/> with two more numbers.</summary>
public sealed record RecordingListDto
{
    /// <summary>By episode number.</summary>
    public required IReadOnlyList<RecordingSummaryDto> Items { get; init; }

    /// <summary>The number of all recordings that the series has now.</summary>
    public required int Total { get; init; }

    /// <summary>The most recordings of the series. Null when it does not record.</summary>
    public required int? Maximum { get; init; }

    /// <summary>The saved results that match the filter, recorded or not. Null when the series does not record.</summary>
    public required int? Matching { get; init; }
}
