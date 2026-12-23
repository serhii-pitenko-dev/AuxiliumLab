using AiSandBox.UI.Web.Api;
using MudBlazor;

namespace AiSandBox.UI.Web.Shell;

/// <summary>
/// Shows a message at the bottom right for some seconds. Errors and warnings are also kept in the
/// <see cref="NotificationHistory"/>.
/// </summary>
internal sealed class Notifications(ISnackbar snackbar, NotificationHistory history)
{
    public void Success(string text) => Show(Severity.Success, text);

    public void Warning(string text)
    {
        history.Add(NotificationLevel.Warning, text);
        Show(Severity.Warning, text);
    }

    /// <param name="exception">A failed command or read. Its code is shown in words.</param>
    /// <param name="subject">What it was about, for example <c>Series 16</c>.</param>
    /// <param name="text">Only when another text than that of the code is right.</param>
    public void Error(ApiException exception, string? subject = null, string? text = null)
    {
        text ??= ErrorTexts.Get(exception.Code);
        if (subject is not null)
        {
            text = $"{subject}: {text}";
        }

        history.Add(NotificationLevel.Error, text, exception.Code, exception.TraceId);
        Show(Severity.Error, text, exception.TraceId);
    }

    private void Show(Severity severity, string text, string? traceId = null) =>
        snackbar.Add<NotificationMessage>(
            new Dictionary<string, object>
            {
                [nameof(NotificationMessage.Text)] = text,
                [nameof(NotificationMessage.TraceId)] = traceId ?? "",
            },
            severity);
}
