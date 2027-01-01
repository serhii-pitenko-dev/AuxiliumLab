using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>What names the row of a list, from a row that is shown. The same as Host gives for all rows at once.</summary>
internal static class ListedRows
{
    public static ListedRowDto Of(TrainingSummaryDto training) => new(training.Id, training.Name, training.State);

    public static ListedRowDto Of(SeriesDto series) => new(series.Id, Name: null, series.State);

    public static ListedRowDto Of(RecordingSummaryDto recording) => new(recording.Episode, Name: null, State: null);

    /// <summary>The series or training has ended: both use the same words for it. A recording is always finished.</summary>
    public static bool IsFinished(this ListedRowDto row) =>
        row.State is null or SeriesStates.Completed or SeriesStates.Failed;
}
