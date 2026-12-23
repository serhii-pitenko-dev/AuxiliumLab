using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Series.Executions;

/// <summary>
/// A row of Executions. The same object for as long as the series is shown, so that a poll does not draw the row anew under
/// the mouse.
/// </summary>
internal sealed class SeriesRow(SeriesDto series)
{
    /// <summary>As it was at the last read.</summary>
    public SeriesDto Series { get; set; } = series;

    /// <summary>The command that waits for its answer.</summary>
    public SeriesCommand? Waiting { get; set; }

    /// <summary>The card of the series is shown.</summary>
    public bool IsOpen { get; set; }

    public double DonePercent => 100.0 * Series.Done / Series.Episodes;
}
