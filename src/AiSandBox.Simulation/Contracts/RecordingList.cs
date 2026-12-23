namespace AiSandBox.Simulation.Contracts;

/// <summary>A page of the recordings of a series, without their bodies.</summary>
/// <param name="Items">By episode number.</param>
/// <param name="Total">The number of all recordings that the series has now.</param>
/// <param name="Maximum">The most recordings of the series. Null when it does not record.</param>
/// <param name="Matching">
/// The saved results that match the filter, recorded or not. Null when the series does not record.
/// </param>
public sealed record RecordingList(
    IReadOnlyList<RecordingSummary> Items,
    int Total,
    int? Maximum,
    int? Matching);
