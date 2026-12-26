namespace AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

/// <summary>The size of a drawing and of the field in it that the axes enclose. One unit is one pixel of the screen.</summary>
/// <param name="Width">Of the whole drawing.</param>
/// <param name="Bottom">The space under the field, for the labels and the name of the horizontal axis.</param>
public sealed record ChartArea(double Width, double Bottom = ChartArea.UsualBottom)
{
    public const double Height = 340;

    /// <summary>For the labels of the vertical axis.</summary>
    public const double Left = 76;

    public const double Right = 20;
    public const double Top = 20;
    public const double UsualBottom = 48;

    private const double SmallestField = 60;

    /// <summary>Of a character of a label, rounded up. The browser alone knows the real width.</summary>
    private const double CharacterWidth = 7;

    public double FieldWidth => Math.Max(SmallestField, Width - Left - Right);

    public double FieldHeight => Height - Top - Bottom;

    /// <summary>The right side of the field.</summary>
    public double FieldEnd => Left + FieldWidth;

    /// <summary>The lower side of the field.</summary>
    public double Base => Height - Bottom;

    public double GetX(ChartScale scale, double value) => Left + scale.GetPosition(value, FieldWidth);

    /// <summary>Where the text under a line of the grid has its middle: under the line, unless the drawing would cut it there.</summary>
    public double GetLabelX(AxisLabel label) => Math.Min(label.Position, Width - (label.Text.Length * CharacterWidth / 2));

    /// <summary>Values grow from bottom to top, and the drawing from top to bottom.</summary>
    public double GetY(ChartScale scale, double value) => Base - scale.GetPosition(value, FieldHeight);
}
