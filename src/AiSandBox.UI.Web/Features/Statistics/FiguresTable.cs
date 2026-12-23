using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>The series and figures of the shown page, and the ticks of all pages.</summary>
internal sealed class FiguresTable
{
    /// <summary>The most series that one request for figures can have.</summary>
    private const int MaxSeries = 10;

    private const int MinCompared = 2;

    /// <summary>Every series that was shown: its ticks and figures are still there when its page is shown again.</summary>
    private readonly Dictionary<long, FiguresRow> known = [];

    public Paging Paging { get; } = new(MaxSeries);

    /// <summary>Null before the first answer.</summary>
    public IReadOnlyList<FiguresRow>? Rows { get; private set; }

    /// <summary>The ids of the ticked series, highest first.</summary>
    public IReadOnlyList<long> Ticked =>
        [.. known.Values.Where(row => row.IsTicked).Select(row => row.Series.Id).OrderDescending()];

    public bool CanCompare => Ticked.Count is >= MinCompared and <= MaxSeries;

    /// <returns>False when the page no longer exists; the last one that does has to be read.</returns>
    public bool Show(PagedListDto<SeriesDto> answer)
    {
        if (!Paging.Accept(answer.Total))
        {
            return false;
        }

        Rows = [.. answer.Items.Select(GetRow)];
        return true;
    }

    /// <summary>The series of the page whose figures have to be read.</summary>
    public IReadOnlyList<long> GetIdsToRead() =>
        [.. (Rows ?? []).Where(row => row.NeedsFigures).Select(row => row.Series.Id)];

    public void Show(SeriesComparisonDto answer)
    {
        foreach (var figures in answer.Series)
        {
            known[figures.Series.Id].Figures = figures;
        }
    }

    public void Untick(IEnumerable<long> ids)
    {
        foreach (var id in ids)
        {
            known[id].IsTicked = false;
        }
    }

    private FiguresRow GetRow(SeriesDto series)
    {
        if (known.TryGetValue(series.Id, out var row))
        {
            row.Series = series;
            return row;
        }

        return known[series.Id] = new FiguresRow(series);
    }
}
