namespace AiSandBox.UI.Web.Features.Statistics;

/// <param name="Text">The rounded figure, or a dash.</param>
/// <param name="Reason">Why there is no figure, null when there is one.</param>
/// <param name="Detail">The numbers behind the figure, where they help to judge it.</param>
public sealed record FigureText(string Text, string? Reason = null, string? Detail = null);
