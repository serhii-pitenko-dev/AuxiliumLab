using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>A series in the table of figures. The same object for as long as the page is open.</summary>
internal sealed class FiguresRow(SeriesFiguresDto figures)
{
    /// <summary>As they were at the last read.</summary>
    public SeriesFiguresDto Figures { get; set; } = figures;

    public SeriesDto Series => Figures.Series;

    /// <summary>The other figures are shown under the row.</summary>
    public bool IsOpen { get; set; }
}
