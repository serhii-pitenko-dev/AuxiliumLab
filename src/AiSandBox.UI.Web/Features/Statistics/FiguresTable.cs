using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>The figures of the shown page, and the ticks of all pages.</summary>
internal sealed class FiguresTable
{
    private const int PageSize = 30;
    private const int MinCompared = 2;

    /// <summary>The most series that one comparison can have.</summary>
    private const int MaxCompared = 10;

    /// <summary>Every series that was shown: its panel is still open when its page is shown again.</summary>
    private readonly Dictionary<long, FiguresRow> known = [];

    /// <summary>Ids only: a ticked series can be on a page that was never shown.</summary>
    private readonly HashSet<long> ticked = [];

    public Paging Paging { get; } = new(PageSize);

    /// <summary>Null before the first answer.</summary>
    public IReadOnlyList<FiguresRow>? Rows { get; private set; }

    /// <summary>The ids of the ticked series, highest first.</summary>
    public IReadOnlyList<long> Ticked => [.. ticked.OrderDescending()];

    public bool CanCompare => ticked.Count is >= MinCompared and <= MaxCompared;

    /// <summary>Why the ticked series cannot be shown on the page <i>Charts</i>. Null when they can.</summary>
    public string? ChartReason => ticked.Count switch
    {
        0 => "Tick the series to show",
        > RunSet.Max => $"At most {RunSet.Max} series can be shown",
        _ => null,
    };

    /// <summary>Which series are ticked, because they can be on another page. Null when none is.</summary>
    public string? Selection => ticked.Count switch
    {
        0 => null,
        1 => $"{SelectedSeries}, tick the ones to compare with",
        > MaxCompared => $"{SelectedSeries}, at most {MaxCompared} can be compared",
        _ => SelectedSeries,
    };

    private string SelectedSeries => $"Series {string.Join(", ", Ticked)} selected";

    /// <returns>False when the page no longer exists; the last one that does has to be read.</returns>
    public bool Show(PagedListDto<SeriesFiguresDto> answer)
    {
        if (!Paging.Accept(answer.Total))
        {
            return false;
        }

        Rows = [.. answer.Items.Select(GetRow)];
        return true;
    }

    public bool IsTicked(long id) => ticked.Contains(id);

    public void Tick(long id, bool isTicked)
    {
        if (isTicked)
        {
            ticked.Add(id);
        }
        else
        {
            ticked.Remove(id);
        }
    }

    public void Untick(IEnumerable<long> ids) => ticked.ExceptWith(ids);

    private FiguresRow GetRow(SeriesFiguresDto figures)
    {
        if (known.TryGetValue(figures.Series.Id, out var row))
        {
            row.Figures = figures;
            return row;
        }

        return known[figures.Series.Id] = new FiguresRow(figures);
    }
}
