using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// The ticked rows of one list, on all its pages. Not the selection of MudTable: with Items it forgets the rows that are not on
/// the shown page. Only rows are kept that were ticked, so a row that comes later never is.
/// </summary>
public sealed class RowSelection
{
    private readonly Dictionary<long, ListedRowDto> ticked = [];

    public int Count => ticked.Count;

    /// <summary>A copy, highest id first.</summary>
    public IReadOnlyList<ListedRowDto> Rows => [.. ticked.Values.OrderByDescending(row => row.Id)];

    public bool IsTicked(long id) => ticked.ContainsKey(id);

    /// <summary>Whether all rows of a page are ticked. Null when only some are.</summary>
    public bool? IsPageTicked(IReadOnlyCollection<ListedRowDto> page)
    {
        var count = page.Count(row => IsTicked(row.Id));
        return count == 0 ? false : count == page.Count ? true : null;
    }

    public void Tick(IEnumerable<ListedRowDto> rows)
    {
        foreach (var row in rows)
        {
            ticked[row.Id] = row;
        }
    }

    public void Untick(IEnumerable<long> ids)
    {
        foreach (var id in ids)
        {
            ticked.Remove(id);
        }
    }

    public void Clear() => ticked.Clear();

    /// <summary>
    /// Part of every read of the list: finds the ticked rows that no longer exist. All ids are read only when the page does not
    /// answer it.
    /// </summary>
    /// <param name="page">The rows of the page that was just read.</param>
    /// <param name="total">The number of all rows of the list.</param>
    /// <param name="readAll">Reads the rows of all pages.</param>
    /// <returns>Takes their ticks away, and takes over the states and names of the others.</returns>
    public async Task<Action> CheckAsync(
        IReadOnlyList<ListedRowDto> page, int total, Func<Task<IReadOnlyList<ListedRowDto>>> readAll)
    {
        // Only these: a row that is ticked during the read can be newer than the answer.
        long[] asked = [.. ticked.Keys];
        var isOnPage = page.Select(row => row.Id).ToHashSet();
        var existing = page.Count == total || asked.All(isOnPage.Contains) ? page : await readAll();
        return () =>
        {
            var found = existing.ToDictionary(row => row.Id);
            foreach (var id in asked.Where(IsTicked))
            {
                if (found.TryGetValue(id, out var row))
                {
                    ticked[id] = row;
                }
                else
                {
                    ticked.Remove(id);
                }
            }
        };
    }
}
