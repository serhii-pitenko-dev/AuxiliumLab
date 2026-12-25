using MudBlazor;

namespace AiSandBox.UI.Web.Shell;

internal static class UiTheme
{
    /// <summary>The blue of Microsoft Azure. White text on it has a contrast of 4.5 to 1.</summary>
    private const string Primary = "#0078D4";

    /// <summary>Fonts of the computer only: the UI has to work offline.</summary>
    public static readonly MudTheme Value = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = Primary,
            AppbarBackground = Primary,
            // Warnings are yellow; the default of MudBlazor is orange.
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
