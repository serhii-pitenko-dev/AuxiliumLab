using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Series.Executions;

/// <summary>One of the two lists of Executions: its page and the rows of it.</summary>
/// <param name="origin">Which series it has, one of <see cref="SeriesOrigins"/>.</param>
internal sealed class SeriesTable(string origin)
{
    private const int PageSize = 20;

    /// <summary>
    /// The shown rows, and those with a waiting command that have left the page: they can come back before the answer.
    /// </summary>
    private Dictionary<long, SeriesRow> known = [];

    public Paging Paging { get; } = new(PageSize);

    public RowSelection Selection { get; } = new();

    public SeriesFilterDto Filter { get; } = new() { Origin = origin };

    /// <summary>The series that make the mark of this list while the other one is shown.</summary>
    public SeriesFilterDto UnfinishedFilter { get; } = new() { Origin = origin, Unfinished = true };

    /// <summary>A series of the list is running, queued or interrupted. Known only while the other list is shown.</summary>
    public bool HasUnfinished { get; set; }

    /// <summary>Null before the first answer.</summary>
    public IReadOnlyList<SeriesRow>? Rows { get; private set; }

    /// <summary>Shows an answer.</summary>
    /// <returns>False when the page no longer exists; the last one that does has to be read.</returns>
    public bool Show(PagedListDto<SeriesDto> answer)
    {
        if (!Paging.Accept(answer.Total))
        {
            return false;
        }

        SeriesRow[] rows = [.. answer.Items.Select(GetRow)];
        known = rows.Union(known.Values.Where(row => row.Waiting is not null)).ToDictionary(row => row.Series.Id);
        Rows = rows;
        return true;
    }

    private SeriesRow GetRow(SeriesDto series)
    {
        if (!known.TryGetValue(series.Id, out var row))
        {
            return new SeriesRow(series);
        }

        row.Series = series;
        return row;
    }
}
