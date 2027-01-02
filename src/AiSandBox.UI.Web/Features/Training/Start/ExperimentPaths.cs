using System.Globalization;
using System.Text.RegularExpressions;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>Where Host finds an error in the request of an experiment. Rows, variants and stages are counted from 0 there.</summary>
internal static partial class ExperimentPaths
{
    /// <summary>Before the path of everything that the variants have in common.</summary>
    public const string Training = "training.";

    public static string GetCell(int row, bool isBrain, int variant) => $"settings[{row}].{(isBrain ? "brains" : "numbers")}[{variant}]";

    /// <returns>The row of the table that the error belongs to, and whether it is about one of its cells.</returns>
    public static (int? Row, bool HasCell) FindRow(string path) => RowPath().Match(path) is { Success: true } match
        ? (int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture), match.Groups[2].Success)
        : (null, false);

    /// <param name="path">Without <see cref="Training"/>.</param>
    public static (int Index, string Field)? FindStage(string path) => StagePath().Match(path) is { Success: true } match
        ? (int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture), match.Groups[2].Value)
        : null;

    [GeneratedRegex(@"^settings\[(\d{1,3})\](?:\.(?:numbers|brains)(\[\d{1,3}\])$)?")]
    private static partial Regex RowPath();

    [GeneratedRegex(@"^stages\[(\d{1,3})\]\.(\w+)$")]
    private static partial Regex StagePath();
}
