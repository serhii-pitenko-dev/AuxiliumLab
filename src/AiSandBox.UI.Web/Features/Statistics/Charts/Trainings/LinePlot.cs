using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>A chart of lines as it is drawn. It never changes.</summary>
public sealed record LinePlot
{
    public required ChartArea Area { get; init; }

    public required TrainingAxis Horizontal { get; init; }

    public required TrainingValue Vertical { get; init; }

    public required IReadOnlyList<AxisLabel> HorizontalLabels { get; init; }

    public required IReadOnlyList<AxisLabel> VerticalLabels { get; init; }

    /// <summary>All lines of the chart, also those without a value.</summary>
    public required IReadOnlyList<(ChartLine Line, LineDrawing Drawing)> Lines { get; init; }

    /// <summary>At least one value is drawn.</summary>
    public bool HasValues => Lines.Any(line => line.Drawing.X.Count > 0);
}
