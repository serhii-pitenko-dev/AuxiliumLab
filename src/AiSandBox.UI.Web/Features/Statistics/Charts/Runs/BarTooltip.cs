using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>What the tooltip says about a bar.</summary>
internal static class BarTooltip
{
    /// <param name="plot">With all drawn series: only settings that differ between them are named.</param>
    /// <param name="bar">One of the plot.</param>
    public static IReadOnlyList<(string Label, string Value)> GetLines(BarPlot plot, Bar bar)
    {
        var series = bar.Figures.Series;
        var all = plot.Bars.Select(other => other.Figures.Series).ToList();
        var ended = RunValue.GetEnded(series);
        return
        [
            ("Brains", BrainPair.GetFullName(series)),
            .. RunSetting.All
                .Where(setting => setting.Differs(all))
                .Select(setting => (setting.Name, Value: setting.Get(series)))
                .Where(line => line.Value is not null)
                .Select(line => (line.Name, line.Value!)),
            ("Episodes with a result", Format.Count(ended)),
            ("Episodes without a result", Format.Count(series.Episodes - ended)),
            (plot.Vertical.Name, GetValue(plot.Vertical, bar.Figures)),
        ];
    }

    private static string GetValue(RunValue vertical, SeriesFiguresDto figures) => vertical.Get(figures) is { } value
        ? vertical.Format(value) + (vertical.GetDetail(figures) is { } detail ? $" ({detail})" : "")
        : $"{Format.None} ({vertical.GetReason(figures)})";
}
