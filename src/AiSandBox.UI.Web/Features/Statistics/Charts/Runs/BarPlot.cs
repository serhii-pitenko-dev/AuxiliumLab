using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>A series as a bar.</summary>
/// <param name="Figures">Of the series.</param>
/// <param name="Fill">A number of <see cref="ChartColors"/>.</param>
/// <param name="Value">Null when the series does not have it. Its place stays.</param>
/// <param name="Text">Over the bar: the value, or a dash. Null when there is no room for it.</param>
/// <param name="Center">The middle of the bar in the drawing.</param>
/// <param name="Top">The upper side of the bar, without a value the base.</param>
public sealed record Bar(SeriesFiguresDto Figures, int Fill, double? Value, string? Text, double Center, double Top);

/// <summary>The series with the same value on the horizontal axis.</summary>
/// <param name="Text">This value.</param>
/// <param name="Center">The middle of the group in the drawing.</param>
/// <param name="Line">0 or higher: the texts of narrow groups are in several lines.</param>
/// <param name="Bars">By pair of brains, then by id.</param>
public sealed record BarGroup(string Text, double Center, int Line, IReadOnlyList<Bar> Bars);

/// <summary>A chart of runs as it is drawn.</summary>
public sealed record BarPlot
{
    public const double LineHeight = 16;

    private const double WidestBar = 48;
    private const double GapOfBars = 2;
    private const int VerticalSteps = 5;

    /// <summary>About the width of a character of a label.</summary>
    private const double CharacterWidth = 7;

    private const int MaxLines = 3;

    public required ChartArea Area { get; init; }

    public required RunAxis Horizontal { get; init; }

    public required RunValue Vertical { get; init; }

    public required IReadOnlyList<AxisLabel> VerticalLabels { get; init; }

    public required IReadOnlyList<BarGroup> Groups { get; init; }

    public required double BarWidth { get; init; }

    public IEnumerable<Bar> Bars => Groups.SelectMany(group => group.Bars);

    /// <param name="runs">Those that have been read.</param>
    /// <param name="horizontal">A series without a value on it is not drawn.</param>
    /// <param name="vertical">A series without a value on it keeps its place.</param>
    /// <param name="width">Of the drawing.</param>
    public static BarPlot Create(IEnumerable<ShownRun> runs, RunAxis horizontal, RunValue vertical, double width)
    {
        var groups = runs
            .Where(run => run.Figures is not null)
            .Select(run => (Run: run, Figures: run.Figures!, Group: horizontal.GetGroup(run.Figures!.Series)))
            .Where(item => item.Group is not null)
            .GroupBy(item => item.Group!.Value)
            .OrderBy(group => group.Key.Order)
            .ThenBy(group => group.Key.ThenBy)
            .Select(group => (group.Key.Text, Runs: group.OrderBy(item => item.Run.Fill).ThenBy(item => item.Run.Id).ToList()))
            .ToList();

        // Every group has the room of one more bar, and what is left is shared by all groups.
        var count = Math.Max(1, groups.Sum(group => group.Runs.Count));
        var fieldWidth = new ChartArea(width).FieldWidth;
        var slot = Math.Min(WidestBar + GapOfBars, fieldWidth / (count + groups.Count));
        var gap = (fieldWidth - (slot * count)) / Math.Max(1, groups.Count);

        var longest = groups.Select(group => group.Text.Length).DefaultIfEmpty().Max();
        var lines = Math.Clamp((int)Math.Ceiling((longest + 1) * CharacterWidth / (slot + gap)), 1, MaxLines);
        var area = new ChartArea(width, ChartArea.UsualBottom + ((lines - 1) * LineHeight));
        var values = groups.SelectMany(group => group.Runs).Select(item => vertical.Get(item.Figures)).ToList();
        var scale = GetScale(vertical, values.Max() ?? 0);
        var texts = values.Select(value => GetText(vertical, value)).ToList();
        var haveRoom = texts.TrueForAll(text => text.Length * CharacterWidth <= slot);

        var x = ChartArea.Left;
        List<BarGroup> drawn = [];
        foreach (var (text, members) in groups)
        {
            var start = x + (gap / 2);
            drawn.Add(new BarGroup(
                text,
                start + (slot * members.Count / 2),
                drawn.Count % lines,
                [.. members.Select((item, index) => CreateBar(item.Figures, item.Run.Fill, start + (slot * (index + 0.5))))]));
            x += gap + (slot * members.Count);
        }

        return new BarPlot
        {
            Area = area,
            Horizontal = horizontal,
            Vertical = vertical,
            VerticalLabels =
            [
                .. scale.GetTicks().Select(value => new AxisLabel(
                    area.GetY(scale, value),
                    vertical.IsShare ? ChartTexts.PercentLabel(value) : ChartTexts.Label(value, scale.Step))),
            ],
            Groups = drawn,
            BarWidth = Math.Max(1, slot - GapOfBars),
        };

        Bar CreateBar(SeriesFiguresDto figures, int fill, double center)
        {
            var value = vertical.Get(figures);
            // Without its text a bar of 0 could not be told from a missing one.
            var text = haveRoom || value is null or 0 ? GetText(vertical, value) : null;
            return new Bar(figures, fill, value, text, center, area.GetY(scale, value ?? 0));
        }
    }

    /// <summary>The bar over or under the pointer: its whole height counts, because a low one is hard to hit.</summary>
    public Bar? Find(double x) =>
        Bars.FirstOrDefault(bar => Math.Abs(bar.Center - x) <= (BarWidth + GapOfBars) / 2);

    private static string GetText(RunValue vertical, double? value) => value switch
    {
        null => Shell.Format.None,
        0 => "0",
        { } number => vertical.Format(number),
    };

    /// <summary>Bars begin at 0.</summary>
    private static ChartScale GetScale(RunValue vertical, double max) =>
        vertical.IsShare || max <= 0 ? new ChartScale(0, 1, 0.2) : ChartScale.Fit(0, max, VerticalSteps);
}
