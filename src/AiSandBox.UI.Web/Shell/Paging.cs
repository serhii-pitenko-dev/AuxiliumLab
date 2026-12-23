namespace AiSandBox.UI.Web.Shell;

/// <summary>Which page of a list is shown.</summary>
/// <param name="size">The number of items of a page.</param>
internal sealed class Paging(int size)
{
    public int Size { get; } = size;

    /// <summary>From 1.</summary>
    public int Page { get; private set; } = 1;

    /// <summary>The items of the whole list at the last read.</summary>
    public int Total { get; private set; }

    /// <summary>At least 1, also of an empty list.</summary>
    public int PageCount => Math.Max(1, (Total + Size - 1) / Size);

    public int Skip => (Page - 1) * Size;

    public void GoTo(int page) => Page = page;

    /// <summary>Takes the total of an answer.</summary>
    /// <returns>
    /// False when the page no longer exists. Then <see cref="Page"/> is the last one that does, and has to be read.
    /// </returns>
    public bool Accept(int total)
    {
        Total = total;
        if (Page <= PageCount)
        {
            return true;
        }

        Page = PageCount;
        return false;
    }
}
