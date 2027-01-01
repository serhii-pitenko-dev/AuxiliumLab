using System.Globalization;
using System.Text;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// Where things are in the drawing of a map: one unit is one cell, and Y grows down. This class is the only place that flips Y.
/// </summary>
public sealed record MapGeometry(int Width, int Height)
{
    /// <summary>The size of the longer side on the screen, about. Lines and labels get their thickness from it.</summary>
    private const double UsualPixels = 640;

    /// <summary>
    /// The arrow of a trail ends this far from the centre of the actor, at its edge, so that its id stays free.
    /// </summary>
    public const double ArrowEnd = 0.36;

    /// <summary>A small map does not fill the panel: cells do not get larger than this.</summary>
    private const int LargestCell = 64;

    /// <summary>About a pixel of the screen, in cells.</summary>
    public double Pixel { get; } = Math.Max(Math.Max(Width, Height), UsualPixels / LargestCell) / UsualPixels;

    public double FontSize => 12 * Pixel;

    /// <summary>For the labels of the rows.</summary>
    public double LeftMargin => 24 * Pixel;

    /// <summary>For the labels of the columns.</summary>
    public double BottomMargin => 18 * Pixel;

    /// <summary>On a large map larger than its cell, so that the actor can still be seen.</summary>
    public double ActorRadius => Math.Max(ArrowEnd, 5 * Pixel);

    /// <summary>
    /// The side of the square of an enemy, as wide as an actor. Its corners are seen also when the hero is in the same cell.
    /// </summary>
    public double EnemySize => 2 * ActorRadius;

    public double HighlightWidth => 2 * Pixel;

    /// <summary>Of the ring around the chosen actor: outside of the corners of an enemy, on a map of any size.</summary>
    public double HighlightRadius => (Math.Sqrt(2) * ActorRadius) + HighlightWidth;

    public double TrailWidth => Math.Max(0.08, 2 * Pixel);

    /// <summary>Not longer than the way from the centre of the cell before.</summary>
    public double ArrowSize => Math.Min(3 * TrailWidth, 1 - ArrowEnd);

    /// <summary>The whole drawing in relation to its height.</summary>
    public string AspectRatio => Text($"{Width + LeftMargin:0.####} / {Height + BottomMargin:0.####}");

    public string ViewBox =>
        Text($"{-LeftMargin:0.####} 0 {Width + LeftMargin:0.####} {Height + BottomMargin:0.####}");

    /// <summary>The largest width of the drawing that fits its size container, for CSS.</summary>
    public string LargestWidth =>
        Text($"min(100cqw, {(Width + LeftMargin) * LargestCell:0}px, calc(100cqh * {(Width + LeftMargin) / (Height + BottomMargin):0.####}))");

    /// <summary>The grid without the labels, for an element over the drawing.</summary>
    public string GridStyle => Text(
        $"left: {Percent(LeftMargin, Width + LeftMargin)}; top: 0; right: 0; bottom: {Percent(BottomMargin, Height + BottomMargin)}");

    public static double GetColumn(PositionDto cell) => cell.X;

    /// <summary>The upper side of the cell.</summary>
    public double GetRow(PositionDto cell) => Height - 1 - cell.Y;

    public (double X, double Y) GetCenter(PositionDto cell) => (GetColumn(cell) + 0.5, GetRow(cell) + 0.5);

    /// <summary>One cell in this direction in the drawing.</summary>
    public static (double X, double Y) GetDirection(string direction) => direction switch
    {
        StepActions.Up => (0, -1),
        StepActions.Down => (0, 1),
        StepActions.Left => (-1, 0),
        StepActions.Right => (1, 0),
        StepActions.UpLeft => (-1, -1),
        StepActions.UpRight => (1, -1),
        StepActions.DownLeft => (-1, 1),
        StepActions.DownRight => (1, 1),
        _ => (0, 0),
    };

    /// <summary>The cell under the mouse. Null outside of the grid, or when the size of the element is not known.</summary>
    /// <param name="x">From the left side of the element that covers the grid.</param>
    /// <param name="y">From its upper side.</param>
    /// <param name="width">Its size on the screen.</param>
    /// <param name="height">Its size on the screen.</param>
    public PositionDto? GetCell(double x, double y, double width, double height)
    {
        if (width <= 0 || height <= 0 || x < 0 || y < 0 || x > width || y > height)
        {
            return null;
        }

        // The mouse can be exactly on the far side.
        var column = Math.Min((int)(x / width * Width), Width - 1);
        var row = Math.Min((int)(y / height * Height), Height - 1);
        return new PositionDto(column, Height - 1 - row);
    }

    /// <summary>The coordinates that get a label: all of them on a small map, every 5th or 10th on a larger one.</summary>
    public IEnumerable<int> GetLabels(int size)
    {
        var step = Math.Max(Width, Height) switch
        {
            <= 25 => 1,
            <= 50 => 5,
            _ => 10,
        };
        return Enumerable.Range(0, size).Where(value => value % step == 0);
    }

    /// <summary>Cells for one element of the drawing: a rectangle for each run.</summary>
    public string GetRectangles(IEnumerable<CellRunDto> runs)
    {
        var path = new StringBuilder();
        foreach (var run in runs)
        {
            var first = new PositionDto(run.From, run.Y);
            var length = run.To - run.From + 1;
            path.Append(CultureInfo.InvariantCulture, $"M{GetColumn(first)} {GetRow(first)}h{length}v1h-{length}z");
        }

        return path.ToString();
    }

    /// <summary>For an attribute of the drawing: with a point, whatever the culture is.</summary>
    public static string Text(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    /// <inheritdoc cref="Text(double)"/>
    public static string Text(FormattableString value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Percent(double part, double whole) => Text($"{100 * part / whole:0.####}%");
}
