using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Series.Executions;

/// <summary>What the card of a series shows, except its links.</summary>
internal static class SeriesCardLines
{
    public static IReadOnlyList<(string Label, string Value)> Get(SeriesDto series, TimeZoneInfo zone)
    {
        List<(string Label, string Value)> lines =
        [
            .. SeriesTexts.GetSettings(series),
            ("Episodes", Format.Count(series.Episodes)),
            ("Won", Format.Count(series.Won)),
            ("Lost", Format.Count(series.Lost)),
            ("Failed", Format.Count(series.Failed)),
            ("Running time", Format.Duration(series.RunningSeconds)),
            ("Created", Format.LocalTime(series.Created, zone)),
            ("First started", GetTime(series.FirstStarted)),
            ("Ended", GetTime(series.Ended)),
        ];
        if (series.FailureReason is { } reason)
        {
            lines.Add(("Failure reason", SeriesTexts.GetFailureReason(reason)));
        }

        if (series.LastErrorCode is { } code)
        {
            lines.Add(("Last error", $"{ErrorTexts.Get(code)} ({code})"));
        }

        return lines;

        string GetTime(DateTimeOffset? time) => time is { } value ? Format.LocalTime(value, zone) : Format.None;
    }
}
