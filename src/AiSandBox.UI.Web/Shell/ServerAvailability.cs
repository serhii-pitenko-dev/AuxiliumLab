namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// Whether the server and its database could be used at the last read. While they cannot, the bar is shown at the top.
/// </summary>
internal sealed class ServerAvailability(NotificationHistory history)
{
    public const string UnavailableText = "Server or database unavailable, retrying...";
    public const string AvailableText = "Server and database are available again.";

    /// <summary>A read that needs the database has failed. Only such a read can show that it is back.</summary>
    private bool isDatabaseMissed;

    public event Action? Changed;

    public bool IsAvailable { get; private set; } = true;

    /// <param name="needsDatabase">False: the read says nothing about the database.</param>
    public void ReportAvailable(bool needsDatabase = true)
    {
        if (needsDatabase || !isDatabaseMissed)
        {
            isDatabaseMissed = false;
            Set(isAvailable: true, AvailableText);
        }
    }

    /// <inheritdoc cref="ReportAvailable"/>
    public void ReportUnavailable(bool needsDatabase = true)
    {
        isDatabaseMissed |= needsDatabase;
        Set(isAvailable: false, UnavailableText);
    }

    private void Set(bool isAvailable, string text)
    {
        if (IsAvailable == isAvailable)
        {
            return;
        }

        IsAvailable = isAvailable;
        history.Add(NotificationLevel.Warning, text);
        Changed?.Invoke();
    }
}
