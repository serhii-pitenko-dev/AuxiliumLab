using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Recordings;

internal static class RecordingTexts
{
    /// <summary><c>16 · Random · 12 recordings</c>, or <c>no recording</c> for a series that does not record.</summary>
    public static string GetChoice(SeriesDto series) =>
        $"{series.Id} · {SeriesTexts.GetBrains(series)} · "
        + (series.Recording is null ? "no recording" : GetCount(series.Recordings));

    /// <summary><c>12 of 100 recorded, 3,540 matching</c></summary>
    public static string GetTotals(RecordingListDto recordings) =>
        $"{Format.Count(recordings.Total)} of {Format.Count(recordings.Maximum ?? 0)} recorded, "
        + $"{Format.Count(recordings.Matching ?? 0)} matching";

    /// <summary><c>Series 16 · Episode 2 · exit reached · 5 turns, 15 steps</c></summary>
    public static string GetLine(long seriesId, RecordingSummaryDto recording) =>
        $"Series {seriesId} · Episode {recording.Episode} · {SeriesTexts.GetOutcome(recording.Outcome, recording.CaughtBy)} · "
        + $"{JournalTexts.GetCount(recording.Turns, "turn")}, {JournalTexts.GetSteps(recording.Steps, recording.AllSteps)}";

    /// <summary><c>15</c>, or <c>1 (3 of all actors)</c> when the enemies have acted too.</summary>
    public static string GetSteps(RecordingSummaryDto recording) => recording.Steps == recording.AllSteps
        ? Format.Count(recording.Steps)
        : $"{Format.Count(recording.Steps)} ({Format.Count(recording.AllSteps)} of all actors)";

    public static string GetDeletionQuestion(long seriesId, int count) =>
        $"Delete {GetCount(count)} of series {seriesId}? Results and figures stay.";

    private static string GetCount(int count) => JournalTexts.GetCount(count, "recording");
}
