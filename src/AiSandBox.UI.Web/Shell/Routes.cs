using AiSandBox.Api.Dtos;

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
    public const string StartTraining = "/trainings/start";
    public const string Trainings = "/trainings";

    /// <summary>The page of one training, see <see cref="GetTraining"/>.</summary>
    public const string Training = "/trainings/{Id:long}";

    public const string SeriesFigures = "/statistics";
    public const string Charts = "/charts";
    public const string NotFound = "/not-found";

    /// <summary>
    /// The name of the parameter in the address of <see cref="Recordings"/> with the id of the chosen series. In that of
    /// <see cref="Charts"/> once for every series to show.
    /// </summary>
    public const string SeriesParameter = "series";

    /// <summary>The same with the number of the opened episode, only together with a series.</summary>
    public const string EpisodeParameter = "episode";

    /// <summary>The same in the address of <see cref="SeriesFigures"/> with the id of a series to compare.</summary>
    public const string CompareParameter = "compare";

    /// <summary>The same in the address of <see cref="Charts"/> with the id of a training to show.</summary>
    public const string TrainingParameter = "training";

    /// <summary>
    /// The same in the address of <see cref="Run"/> and <see cref="StartSeries"/> with the id of the trained model to choose.
    /// </summary>
    public const string ModelParameter = "model";

    /// <summary>The same with the side of this model, one of <see cref="ActorSides"/>. Omitted: the hero.</summary>
    public const string ModelSideParameter = "side";

    public static string GetTraining(long id) => $"{Trainings}/{id}";

    /// <summary>The form of a live run with a trained model chosen.</summary>
    public static string GetRun(long modelId, string side = ActorSides.Hero) => $"{Run}?{GetModelQuery(modelId, side)}";

    /// <summary>The form of series with a trained model chosen.</summary>
    public static string GetStartSeries(long modelId, string side = ActorSides.Hero) =>
        $"{StartSeries}?{GetModelQuery(modelId, side)}";

    /// <summary>The recordings page with a series chosen.</summary>
    public static string GetRecordings(long seriesId) => $"{Recordings}?{SeriesParameter}={seriesId}";

    /// <summary>The recordings page with the player.</summary>
    public static string GetRecording(long seriesId, int episode) =>
        $"{GetRecordings(seriesId)}&{EpisodeParameter}={episode}";

    /// <summary>The series figures with a series ticked.</summary>
    public static string GetComparison(long seriesId) => $"{SeriesFigures}?{CompareParameter}={seriesId}";

    /// <summary>The charts with a training added.</summary>
    public static string GetTrainingCharts(long trainingId) => $"{Charts}?{TrainingParameter}={trainingId}";

    /// <summary>The charts of runs with these series added.</summary>
    public static string GetRunCharts(IEnumerable<long> seriesIds) =>
        $"{Charts}?{string.Join('&', seriesIds.Select(id => $"{SeriesParameter}={id}"))}";

    private static string GetModelQuery(long id, string side) => side == ActorSides.Hero
        ? $"{ModelParameter}={id}"
        : $"{ModelParameter}={id}&{ModelSideParameter}={side}";
}
