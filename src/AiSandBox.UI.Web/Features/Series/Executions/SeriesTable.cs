using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Series.Executions;

/// <summary>The rows of the shown page.</summary>
internal sealed class SeriesTable
{
    private const int PageSize = 20;

    /// <summary>
    /// The shown rows, and those with a waiting command that have left the page: they can come back before the answer.
    /// </summary>
    private Dictionary<long, SeriesRow> known = [];

    public Paging Paging { get; } = new(PageSize);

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
