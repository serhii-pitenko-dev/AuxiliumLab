namespace AiSandBox.UI.Web.Shell;

/// <summary>The addresses of the pages.</summary>
internal static class Routes
{
    /// <summary>Shows <see cref="Executions"/>.</summary>
    public const string Root = "/";

    public const string Run = "/run";
    public const string Recordings = "/recordings";
    public const string StartSeries = "/series/start";
    public const string Executions = "/executions";
    public const string SeriesFigures = "/statistics";
    public const string NotFound = "/not-found";

    /// <summary>The name of the parameter in the address of <see cref="Recordings"/> with the id of the chosen series.</summary>
    public const string SeriesParameter = "series";

    /// <summary>The same with the number of the opened episode, only together with a series.</summary>
    public const string EpisodeParameter = "episode";

    /// <summary>The same in the address of <see cref="SeriesFigures"/> with the id of a series to compare.</summary>
    public const string CompareParameter = "compare";

    /// <summary>The recordings page with a series chosen.</summary>
    public static string GetRecordings(long seriesId) => $"{Recordings}?{SeriesParameter}={seriesId}";

    /// <summary>The recordings page with the player.</summary>
    public static string GetRecording(long seriesId, int episode) =>
        $"{GetRecordings(seriesId)}&{EpisodeParameter}={episode}";

    /// <summary>The series figures with a series ticked.</summary>
    public static string GetComparison(long seriesId) => $"{SeriesFigures}?{CompareParameter}={seriesId}";
}
