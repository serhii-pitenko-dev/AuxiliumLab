namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// Whether the server and its database could be used at the last read. While they cannot, the bar is shown at the top.
/// </summary>
internal sealed class ServerAvailability(NotificationHistory history)
{
    public const string UnavailableText = "Server or database unavailable, retrying...";
    public const string AvailableText = "Server and database are available again.";

    public event Action? Changed;

    public bool IsAvailable { get; private set; } = true;

    public void ReportAvailable() => Set(isAvailable: true, AvailableText);

    public void ReportUnavailable() => Set(isAvailable: false, UnavailableText);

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
