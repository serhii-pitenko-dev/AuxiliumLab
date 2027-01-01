namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>Where a field has its label and its hint.</summary>
public enum FieldLayout
{
    /// <summary>As wide as its place, with the label above the value and the hint always shown.</summary>
    Wide,

    /// <summary>With a width of its own, the short label above the value, and the hint only with the focus.</summary>
    Compact,

    /// <summary>The same with the label to the left of the value, on the same line.</summary>
    Row,

    /// <summary>In a table whose heads name the setting and have its hint. Only an error or a reason is shown under the value.</summary>
    Cell,
}
