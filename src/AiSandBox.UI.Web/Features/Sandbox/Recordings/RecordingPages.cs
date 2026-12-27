using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Recordings;

/// <summary>
/// The recordings of one series in pages, by episode number, and the way from a recording to its neighbours. The reads change
/// nothing here: their answer is shown with <see cref="Show"/>, or dropped.
/// </summary>
/// <param name="read">Reads a part of the list: skip, take.</param>
internal sealed class RecordingPages(Func<int, int, CancellationToken, Task<RecordingListDto>> read)
{
    private const int PageSize = 20;

    public Paging Paging { get; } = new(PageSize);

    /// <summary>By episode number. Here, so that no tick goes over to the same episode of another series.</summary>
    public RowSelection Selection { get; } = new();

    /// <summary>The shown page. Null before the first answer.</summary>
    public RecordingListDto? List { get; private set; }

    public void Show(RecordingPage page)
    {
        Paging.GoTo(page.Number);
        Paging.Accept(page.List.Total);
        List = page.List;
    }

    /// <summary>Null when the episode is not on the shown page.</summary>
    public RecordingSummaryDto? Find(int episode) => List?.Items.FirstOrDefault(item => item.Episode == episode);

    /// <summary>Null when the neighbour is not on the shown page.</summary>
    /// <param name="episode">The episode whose neighbour is meant.</param>
    /// <param name="direction">1 for the next one, -1 for the previous one.</param>
    public RecordingSummaryDto? FindNeighbour(int episode, int direction) =>
        List is null ? null : FindNeighbour(List, episode, direction);

    /// <summary>Whether there is a neighbour, also on another page.</summary>
    /// <inheritdoc cref="FindNeighbour(int, int)"/>
    public bool HasNeighbour(int episode, int direction) =>
        Find(episode) is not null
        && (FindNeighbour(episode, direction) is not null
            || (direction > 0 ? Paging.Page < Paging.PageCount : Paging.Page > 1));

    /// <summary>The shown page, or the last one when it no longer exists.</summary>
    public async Task<RecordingPage> ReadShownAsync(CancellationToken cancellationToken)
    {
        var page = await ReadAsync(Paging.Page, cancellationToken);
        while (page.Number > GetPageCount(page))
        {
            page = await ReadAsync(GetPageCount(page), cancellationToken);
        }

        return page;
    }

    /// <summary>
    /// The page with an episode, beginning with the shown one. When the episode has no recording, a page without it.
    /// </summary>
    public async Task<RecordingPage> ReadPageOfAsync(int episode, CancellationToken cancellationToken)
    {
        var page = await ReadShownAsync(cancellationToken);
        var (first, last) = (1, GetPageCount(page));
        while (page.List.Items is { Count: > 0 } items)
        {
            if (episode < items[0].Episode)
            {
                last = page.Number - 1;
            }
            else if (episode > items[^1].Episode)
            {
                first = page.Number + 1;
            }
            else
            {
                break;
            }

            if (first > last)
            {
                break;
            }

            page = await ReadAsync((first + last) / 2, cancellationToken);
        }

        return page;
    }

    /// <summary>
    /// The page with the neighbour of an episode. The search begins at the page that the episode is on now, because new
    /// recordings of a running series move the others to later pages.
    /// </summary>
    /// <returns>A page without a neighbour when there is none.</returns>
    /// <inheritdoc cref="FindNeighbour(int, int)"/>
    public async Task<RecordingPage> ReadNeighbourAsync(
        int episode, int direction, CancellationToken cancellationToken)
    {
        while (true)
        {
            var page = await ReadPageOfAsync(episode, cancellationToken);
            var number = page.Number + direction;
            if (FindNeighbour(page.List, episode, direction) is not null || number < 1 || number > GetPageCount(page))
            {
                return page;
            }

            var next = await ReadAsync(number, cancellationToken);
            // With another total the recordings have moved meanwhile, and the neighbour can be on the page read before.
            if (next.List.Total == page.List.Total)
            {
                return next;
            }
        }
    }

    private static RecordingSummaryDto? FindNeighbour(RecordingListDto list, int episode, int direction) =>
        direction > 0
            ? list.Items.FirstOrDefault(item => item.Episode > episode)
            : list.Items.LastOrDefault(item => item.Episode < episode);

    private static int GetPageCount(RecordingPage page)
    {
        var paging = new Paging(PageSize);
        paging.Accept(page.List.Total);
        return paging.PageCount;
    }

    private async Task<RecordingPage> ReadAsync(int number, CancellationToken cancellationToken) =>
        new(number, await read((number - 1) * PageSize, PageSize, cancellationToken));
}

/// <param name="Number">From 1.</param>
/// <param name="List">Its recordings, and the numbers of the whole list.</param>
internal sealed record RecordingPage(int Number, RecordingListDto List);
