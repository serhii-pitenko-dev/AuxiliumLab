using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>A series in the table of figures. The same object for as long as the page is open.</summary>
internal sealed class FiguresRow(SeriesDto series)
{
    /// <summary>As it was at the last read.</summary>
    public SeriesDto Series { get; set; } = series;

    /// <summary>Null until they have been read. They stay until newer ones are there.</summary>
    public SeriesFiguresDto? Figures { get; set; }

    /// <summary>The other figures are shown under the row.</summary>
    public bool IsOpen { get; set; }

    /// <summary>Chosen for the comparison.</summary>
    public bool IsTicked { get; set; }

    /// <summary>No figures yet, or a result was saved since they were calculated.</summary>
    public bool NeedsFigures => Figures is null || GetCounters(Figures.Series) != GetCounters(Series);

    private static (int Won, int Lost, int Failed) GetCounters(SeriesDto series) =>
        (series.Won, series.Lost, series.Failed);
}
