using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>Reads the cells back from the drawn layer of the vision.</summary>
internal static partial class DrawnVision
{
    /// <summary>The cells as (Row, Column) of the drawing, the top row is 0. Fails when a cell is drawn twice.</summary>
    /// <param name="layer">The one element of the layer.</param>
    public static HashSet<(int Row, int Column)> Read(IElement layer)
    {
        var path = layer.GetAttribute("d")!;
        var parts = RectanglePattern().Matches(path);
        Assert.AreEqual(path.Length, parts.Sum(part => part.Length), $"Something else is drawn too: {path}");
        var cells = new HashSet<(int Row, int Column)>();
        foreach (Match part in parts)
        {
            var (column, row, length) = (Get(part, "x"), Get(part, "y"), Get(part, "length"));
            Assert.AreEqual(length, Get(part, "back"), "The rectangle is not closed.");
            for (var index = 0; index < length; index++)
            {
                Assert.IsTrue(cells.Add((row, column + index)), $"Drawn twice: row {row}, column {column + index}");
            }
        }

        return cells;
    }

    /// <summary>The cells with a sign of a picture that is not one of these.</summary>
    /// <param name="rows">The top row first.</param>
    /// <param name="hidden">The signs of the cells that are not visible.</param>
    public static HashSet<(int Row, int Column)> FromPicture(IReadOnlyList<string> rows, string hidden) =>
    [
        .. from row in Enumerable.Range(0, rows.Count)
           from column in Enumerable.Range(0, rows[row].Length)
           where !hidden.Contains(rows[row][column], StringComparison.Ordinal)
           select (row, column),
    ];

    private static int Get(Match part, string name) => int.Parse(part.Groups[name].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"M(?<x>\d+) (?<y>\d+)h(?<length>\d+)v1h-(?<back>\d+)z")]
    private static partial Regex RectanglePattern();
}
