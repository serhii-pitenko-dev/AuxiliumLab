using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>What the tooltip says about a point of a line.</summary>
/// <param name="Line">Has the whole name.</param>
/// <param name="Stage"><c>stage 2, 20x20</c></param>
/// <param name="Horizontal">The value with the name of its axis.</param>
/// <param name="Vertical">The same. The real one, also when it is drawn on the edge.</param>
/// <param name="Episodes">A share over few episodes says little.</param>
internal sealed record LineTooltip(ChartLine Line, string Stage, string Horizontal, string Vertical, string Episodes)
{
    public static LineTooltip Create(LinePlot plot, LineHit hit)
    {
        var (line, drawing) = plot.Lines[hit.Line];
        var point = drawing.Values.Points[hit.Point];
        return new LineTooltip(
            line,
            GetStage(line, point.Point.Stage),
            $"{plot.Horizontal.Name}: {plot.Horizontal.Format(point.X)}",
            $"{plot.Vertical.Name}: {plot.Vertical.Format(point.Y)}"
                + (plot.Vertical.GetDetail(point.Point) is { } detail ? $" ({detail})" : ""),
            point.Point.Episodes == 1 ? "1 episode" : $"{Format.Count(point.Point.Episodes)} episodes");
    }

    private static string GetStage(ChartLine line, int number) =>
        line.Stages.FirstOrDefault(stage => stage.Number == number) is { } stage
            ? $"stage {number}, {stage.Width}x{stage.Height}"
            : $"stage {number}";
}
