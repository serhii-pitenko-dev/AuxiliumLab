using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Recordings;

internal static class RecordingTexts
{
    /// <summary><c>16 · Random · 12 recordings</c>, or <c>no recording</c> for a series that does not record.</summary>
    public static string GetChoice(SeriesDto series) =>
        $"{series.Id} · {series.Brain} · {(series.Recording is null ? "no recording" : GetCount(series.Recordings))}";

    /// <summary><c>12 of 100 recorded, 3,540 matching</c></summary>
    public static string GetTotals(RecordingListDto recordings) =>
        $"{Format.Count(recordings.Total)} of {Format.Count(recordings.Maximum ?? 0)} recorded, "
        + $"{Format.Count(recordings.Matching ?? 0)} matching";

    public static string GetDeletionQuestion(long seriesId, int count) =>
        $"Delete {GetCount(count)} of series {seriesId}? Results and figures stay.";

    private static string GetCount(int count) => JournalTexts.GetCount(count, "recording");
}
