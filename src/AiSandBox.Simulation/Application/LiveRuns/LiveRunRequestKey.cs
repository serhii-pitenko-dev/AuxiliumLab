namespace AiSandBox.Simulation.Application.LiveRuns;

/// <summary>The request key of a series that is made by saving a live run. It also tells such a series from all others.</summary>
internal static class LiveRunRequestKey
{
    /// <summary>With a colon, which the key of a request to Host cannot have. Saved in the database, so it must not change.</summary>
    public const string Prefix = "live:";

    public static string Create(Guid liveRunId) => $"{Prefix}{liveRunId}";

    public static bool IsOfLiveRun(string? requestKey) => requestKey?.StartsWith(Prefix, StringComparison.Ordinal) is true;
}
