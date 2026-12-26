using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>
/// Makes the plots of one chart. What has not changed since the last plot is the same object in the next one, so nothing is
/// calculated or drawn twice.
/// </summary>
internal sealed class LinePlotter
{
    private const double RoomForHorizontalLabel = 110;
    private const int VerticalSteps = 5;

    private LinePlot? last;
    private (ChartScale Horizontal, ChartScale Vertical)? scales;

    /// <returns>The last plot when nothing in it has changed.</returns>
    public LinePlot Plot(IReadOnlyList<ChartLine> lines, TrainingAxis horizontal, TrainingValue vertical, double width)
    {
        var before = last is not null && last.Horizontal == horizontal && last.Vertical == vertical
            ? last.Lines.ToDictionary(line => line.Line.Key)
            : [];
        var values = lines.Select(line => GetValues(line)).ToList();

        var area = last?.Area.Width == width ? last.Area : new ChartArea(width);
        var now = (
            Horizontal: horizontal.GetScale(
                // Of all points, also those without a value: all charts of the page have the same horizontal axis.
                lines.Max(line => line.Points is [.., var end] ? horizontal.Get(end) : (long?)null) ?? 0,
                Math.Clamp((int)(area.FieldWidth / RoomForHorizontalLabel), 1, 12)),
            Vertical: vertical.FixedScale ?? Fit(values));
        var haveSameAxes = last is not null && last.Horizontal == horizontal && last.Vertical == vertical && last.Area == area
            && scales == now;
        var drawings = lines.Zip(values, (line, value) => (Line: line, Drawing: GetDrawing(line, value))).ToList();
        if (haveSameAxes && drawings.Count == last!.Lines.Count && drawings.Zip(last.Lines).All(pair => AreEqual(pair.First, pair.Second)))
        {
            return last;
        }

        scales = now;
        return last = new LinePlot
        {
            Area = area,
            Horizontal = horizontal,
            Vertical = vertical,
            HorizontalLabels = haveSameAxes
                ? last!.HorizontalLabels
                :
                [
                    .. now.Horizontal.GetTicks().Select(value => new AxisLabel(
                        area.GetX(now.Horizontal, value), horizontal.FormatLabel(value, now.Horizontal.Step))),
                ],
            VerticalLabels = haveSameAxes
                ? last!.VerticalLabels
                :
                [
                    .. now.Vertical.GetTicks().Select(value => new AxisLabel(
                        area.GetY(now.Vertical, value),
                        vertical.FormatLabel(value, now.Vertical.Step),
                        IsZero: value == 0 && now.Vertical.Min < 0)),
                ],
            Lines = drawings,
        };

        LineValues GetValues(ChartLine line) =>
            before.TryGetValue(line.Key, out var known) && ReferenceEquals(known.Line.Points, line.Points)
                ? known.Drawing.Values
                : LineValues.Create(line.Points, line.Side, horizontal, vertical);

        LineDrawing GetDrawing(ChartLine line, LineValues value) =>
            haveSameAxes
            && before.TryGetValue(line.Key, out var known)
            && ReferenceEquals(known.Drawing.Values, value)
            && known.Drawing.Color == line.Color
                ? known.Drawing
                : new LineDrawing(value, area, now.Horizontal, now.Vertical, line.Color, line.IsDashed);
    }

    private static ChartScale Fit(IReadOnlyList<LineValues> lines)
    {
        var values = lines.SelectMany(line => line.Points).Select(point => point.Y).DefaultIfEmpty();
        var (min, max) = (double.PositiveInfinity, double.NegativeInfinity);
        foreach (var value in values)
        {
            (min, max) = (Math.Min(min, value), Math.Max(max, value));
        }

        return ChartScale.Fit(min, max, VerticalSteps);
    }

    /// <summary>The stages come with every read, but the size of their maps never changes.</summary>
    private static bool AreEqual((ChartLine Line, LineDrawing Drawing) one, (ChartLine Line, LineDrawing Drawing) other) =>
        ReferenceEquals(one.Drawing, other.Drawing)
        && one.Line.ShortName == other.Line.ShortName
        && one.Line.FullName == other.Line.FullName;
}
