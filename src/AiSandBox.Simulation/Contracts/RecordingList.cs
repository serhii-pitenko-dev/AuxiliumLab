namespace AiSandBox.Simulation.Contracts;

/// <summary>A page of the recordings of a series, without their bodies.</summary>
/// <param name="Recordings">All recordings that the series has now.</param>
/// <param name="Maximum">The most recordings of the series. Null when it does not record.</param>
/// <param name="Matching">
/// The saved results that match the filter, recorded or not. Null when the series does not record.
/// </param>
/// <param name="Page">By episode number.</param>
public sealed record RecordingList(
    int Recordings,
    int? Maximum,
    int? Matching,
    IReadOnlyList<RecordingSummary> Page);
