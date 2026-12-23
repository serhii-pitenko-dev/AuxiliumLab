namespace AiSandBox.UI.Web.Shell;

/// <summary>The latest errors and warnings, in the memory of the browser.</summary>
internal sealed class NotificationHistory(TimeProvider time)
{
    public const int Capacity = 100;

    private readonly LinkedList<Notification> entries = [];

    public event Action? Changed;

    /// <summary>Newest first.</summary>
    public IReadOnlyCollection<Notification> Entries => entries;

    /// <summary>The entries that came since the history was last opened, also those that are no longer kept.</summary>
    public int Unread { get; private set; }

    public void Add(NotificationLevel level, string text, string? code = null, string? traceId = null)
    {
        entries.AddFirst(new Notification(time.GetUtcNow(), level, text, code, traceId));
        if (entries.Count > Capacity)
        {
            entries.RemoveLast();
        }

        Unread++;
        Changed?.Invoke();
    }

    /// <summary>The user has opened the history.</summary>
    public void MarkRead()
    {
        Unread = 0;
        Changed?.Invoke();
    }

    public void Clear()
    {
        entries.Clear();
        Unread = 0;
        Changed?.Invoke();
    }
}
