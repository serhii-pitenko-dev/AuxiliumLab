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

    public const string Experiments = "/experiments";

    /// <summary>The page of one experiment, see <see cref="GetExperiment"/>.</summary>
    public const string Experiment = "/experiments/{Id:long}";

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

    /// <summary>
    /// The same in the address of <see cref="Charts"/> with the id of a training to show, once for every one. In that of
    /// <see cref="Run"/> and <see cref="StartSeries"/> the training whose models play, together with <see cref="StageParameter"/>.
    /// </summary>
    public const string TrainingParameter = "training";

    /// <summary>The number of the stage whose map, turns and enemies the form gets.</summary>
    public const string StageParameter = "stage";

    /// <summary>
    /// The same in the address of <see cref="Run"/>, <see cref="StartSeries"/> and <see cref="StartTraining"/> with the id of the
    /// series or training whose settings the form gets.
    /// </summary>
    public const string LikeParameter = "like";

    /// <summary>The same in the address of <see cref="StartTraining"/> with the id of the experiment whose settings the form gets.</summary>
    public const string LikeExperimentParameter = "likeExperiment";

    public static string GetTraining(long id) => $"{Trainings}/{id}";

    /// <summary>The form of a live run under the conditions of a stage of a training, with its models.</summary>
    public static string GetRun(long trainingId, int stage) => $"{Run}?{GetStageQuery(trainingId, stage)}";

    /// <summary>The same for a series.</summary>
    public static string GetStartSeries(long trainingId, int stage) => $"{StartSeries}?{GetStageQuery(trainingId, stage)}";

    /// <summary>The form of a live run with the settings of a saved one.</summary>
    public static string GetRunLike(long seriesId) => $"{Run}?{LikeParameter}={seriesId}";

    public static string GetStartSeriesLike(long seriesId) => $"{StartSeries}?{LikeParameter}={seriesId}";

    public static string GetStartTrainingLike(long trainingId) => $"{StartTraining}?{LikeParameter}={trainingId}";

    public static string GetExperiment(long id) => $"{Experiments}/{id}";

    /// <summary>The form of a new training with the settings and variants of an experiment.</summary>
    public static string GetStartTrainingLikeExperiment(long experimentId) =>
        $"{StartTraining}?{LikeExperimentParameter}={experimentId}";

    /// <summary>The recordings page with a series chosen.</summary>
    public static string GetRecordings(long seriesId) => $"{Recordings}?{SeriesParameter}={seriesId}";

    /// <summary>The recordings page with the player.</summary>
    public static string GetRecording(long seriesId, int episode) =>
        $"{GetRecordings(seriesId)}&{EpisodeParameter}={episode}";

    /// <summary>The series figures with a series ticked.</summary>
    public static string GetComparison(long seriesId) => $"{SeriesFigures}?{CompareParameter}={seriesId}";

    /// <summary>The charts with a training added.</summary>
    public static string GetTrainingCharts(long trainingId) => GetTrainingCharts([trainingId]);

    /// <summary>The charts with these trainings added, in this order.</summary>
    public static string GetTrainingCharts(IEnumerable<long> trainingIds) =>
        $"{Charts}?{string.Join('&', trainingIds.Select(id => $"{TrainingParameter}={id}"))}";

    /// <summary>The charts of runs with these series added.</summary>
    public static string GetRunCharts(IEnumerable<long> seriesIds) =>
        $"{Charts}?{string.Join('&', seriesIds.Select(id => $"{SeriesParameter}={id}"))}";

    private static string GetStageQuery(long trainingId, int stage) =>
        $"{TrainingParameter}={trainingId}&{StageParameter}={stage}";
}
