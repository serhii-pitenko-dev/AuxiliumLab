namespace AiSandBox.UI.Web.Features.Statistics;

/// <param name="Text">The rounded figure, or a dash.</param>
/// <param name="Reason">Why there is no figure, null when there is one.</param>
public sealed record FigureText(string Text, string? Reason = null);
