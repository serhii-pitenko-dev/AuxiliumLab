using System.Text;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>A line as it is drawn. It never changes: another object means another drawing.</summary>
public sealed class LineDrawing
{
    /// <summary>The path has two decimals.</summary>
    private const int Hundred = 100;

    public LineDrawing(LineValues values, ChartArea area, ChartScale horizontal, ChartScale vertical, int color, bool isDashed)
    {
        Values = values;
        Color = color;
        IsDashed = isDashed;
        X = [.. values.Points.Select(point => area.GetX(horizontal, point.X))];
        Y = [.. values.Points.Select(point => area.GetY(vertical, point.Y))];
        Path = GetPath(X, Y);
        Marks = [.. Enumerable.Range(0, X.Count).Where(index => values.Points[index].IsFirstOfStage)];
    }

    public LineValues Values { get; }

    /// <summary>A number of <see cref="ChartColors"/>.</summary>
    public int Color { get; }

    public bool IsDashed { get; }

    /// <summary>The places of the points in the drawing, in the order of <see cref="Values"/>.</summary>
    public IReadOnlyList<double> X { get; }

    /// <inheritdoc cref="X"/>
    public IReadOnlyList<double> Y { get; }

    /// <summary>For the attribute <c>d</c>.</summary>
    public string Path { get; }

    /// <summary>The indexes of the points with a mark: the first one of every stage. A single point is one too.</summary>
    public IReadOnlyList<int> Marks { get; }

    private static string GetPath(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        var path = new StringBuilder(16 * x.Count);
        for (var index = 0; index < x.Count; index++)
        {
            path.Append(index == 0 ? 'M' : 'L');
            Append(path, x[index]);
            path.Append(' ');
            Append(path, y[index]);
        }

        return path.ToString();
    }

    /// <summary>Whole numbers only: thousands of formatted decimals take long in the browser.</summary>
    /// <param name="path">Gets the number.</param>
    /// <param name="value">Not negative.</param>
    private static void Append(StringBuilder path, double value)
    {
        var hundredths = (int)Math.Round(value * Hundred);
        path.Append(hundredths / Hundred);
        var rest = hundredths % Hundred;
        if (rest > 0)
        {
            path.Append('.').Append((char)('0' + (rest / 10)));
            if (rest % 10 > 0)
            {
                path.Append((char)('0' + (rest % 10)));
            }
        }
    }
}
