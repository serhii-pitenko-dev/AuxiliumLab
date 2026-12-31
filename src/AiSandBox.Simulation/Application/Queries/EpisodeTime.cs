namespace AiSandBox.Simulation.Application.Queries;

/// <summary>The average time per episode (spec 0021, requirement 43).</summary>
internal static class EpisodeTime
{
    /// <summary>In seconds, from the exact time: a short series would get 0 from whole seconds. Null without an episode.</summary>
    public static double? GetSeconds(TimeSpan runningTime, long episodes) =>
        episodes == 0 ? null : runningTime.TotalSeconds / episodes;
}
