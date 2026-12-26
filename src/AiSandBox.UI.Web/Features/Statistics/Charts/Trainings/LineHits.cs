namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>A point of a line on a <see cref="LinePlot"/>.</summary>
/// <param name="Line">The index of the line.</param>
/// <param name="Point">The index of the point in the drawing of the line.</param>
public readonly record struct LineHit(int Line, int Point);

/// <summary>Which points the pointer means.</summary>
internal static class LineHits
{
    /// <summary>Points that are this close to each other, in pixels, are in the same place.</summary>
    private const double SamePlace = 1;

    /// <summary>
    /// The point that is nearest to a place of the drawing, and of every other line the point that lies on it. In the order of the
    /// lines. Empty when nothing is drawn.
    /// </summary>
    public static IReadOnlyList<LineHit> Find(LinePlot plot, double x, double y)
    {
        var nearest = Enumerable.Range(0, plot.Lines.Count)
            .Select(line => FindNearest(plot, line, x, y))
            .OfType<(LineHit Hit, double Distance)>()
            .ToList();
        if (nearest.Count == 0)
        {
            return [];
        }

        var first = nearest.MinBy(found => found.Distance).Hit;
        var (firstX, firstY) = GetPlace(plot, first);
        return
        [
            .. Enumerable.Range(0, plot.Lines.Count)
                .Select(line => line == first.Line ? first : FindNearest(plot, line, firstX, firstY)?.Hit)
                .OfType<LineHit>()
                .Where(hit =>
                {
                    var (hitX, hitY) = GetPlace(plot, hit);
                    return Math.Abs(hitX - firstX) <= SamePlace && Math.Abs(hitY - firstY) <= SamePlace;
                }),
        ];
    }

    public static (double X, double Y) GetPlace(LinePlot plot, LineHit hit)
    {
        var drawing = plot.Lines[hit.Line].Drawing;
        return (drawing.X[hit.Point], drawing.Y[hit.Point]);
    }

    private static (LineHit Hit, double Distance)? FindNearest(LinePlot plot, int line, double x, double y)
    {
        var drawing = plot.Lines[line].Drawing;
        var (best, distance) = (-1, double.PositiveInfinity);
        for (var index = 0; index < drawing.X.Count; index++)
        {
            var (dx, dy) = (drawing.X[index] - x, drawing.Y[index] - y);
            var square = (dx * dx) + (dy * dy);
            if (square < distance)
            {
                (best, distance) = (index, square);
            }
        }

        return best < 0 ? null : (new LineHit(line, best), distance);
    }
}
