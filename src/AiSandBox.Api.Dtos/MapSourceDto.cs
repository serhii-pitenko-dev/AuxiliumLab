namespace AiSandBox.Api.Dtos;

/// <summary>Where the maps of a series came from.</summary>
/// <param name="Kind">
/// Generated (every episode has its own), Recording (a step of a recording) or Json (given in the request).
/// </param>
/// <param name="SeriesId">Only of a recording, like the other two. It can be deleted by now.</param>
/// <param name="Episode">The number of the recorded episode.</param>
/// <param name="Step">0 is the initial state of the episode.</param>
public sealed record MapSourceDto(string Kind, long? SeriesId = null, int? Episode = null, int? Step = null)
{
    public const string Generated = "Generated";
    public const string Recording = "Recording";
    public const string Json = "Json";
}
