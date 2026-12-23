using MudBlazor;

namespace AiSandBox.UI.Web.Shell;

internal static class UiTheme
{
    /// <summary>Fonts of the computer only: the UI has to work offline.</summary>
    public static readonly MudTheme Value = new()
    {
        // Warnings are yellow; the default of MudBlazor is orange.
        PaletteLight = new PaletteLight
        {
            Warning = "#fbc02d",
            WarningContrastText = "#1f1f1f",
            WarningDarken = "#7a5c00",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["system-ui", "Segoe UI", "Helvetica Neue", "Arial", "sans-serif"],
            },
            // As written, not in capitals.
            Button = new ButtonTypography { TextTransform = "none" },
        },
    };
}
