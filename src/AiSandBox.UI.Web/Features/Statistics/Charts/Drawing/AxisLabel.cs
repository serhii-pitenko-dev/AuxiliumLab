namespace AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

/// <summary>A line of the grid with its text.</summary>
/// <param name="Position">In the drawing.</param>
/// <param name="Text">The value.</param>
/// <param name="IsZero">The line of 0 is stronger, because values are on both sides of it.</param>
public sealed record AxisLabel(double Position, string Text, bool IsZero = false);
