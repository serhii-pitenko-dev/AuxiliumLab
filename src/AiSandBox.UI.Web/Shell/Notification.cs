namespace AiSandBox.UI.Web.Shell;

internal enum NotificationLevel
{
    Warning,
    Error,
}

/// <param name="Time">When it happened.</param>
/// <param name="Level">Successes are not kept, so there is no level for them.</param>
/// <param name="Text">In words, never the text of an exception.</param>
/// <param name="Code">The error code, if there is one.</param>
/// <param name="TraceId">Finds the details in the log of Host, 32 characters.</param>
internal sealed record Notification(
    DateTimeOffset Time, NotificationLevel Level, string Text, string? Code = null, string? TraceId = null);
