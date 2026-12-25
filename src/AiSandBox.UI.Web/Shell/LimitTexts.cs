using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Shell;

/// <summary>The limits of <see cref="OptionsDto"/> as the hint and the error of a field.</summary>
internal static class LimitTexts
{
    /// <summary>1 to 1,000,000</summary>
    public static string GetHint(LimitsDto limits) => $"{Format.Count(limits.Min)} to {Format.Count(limits.Max)}";

    /// <summary>0.1 to 100</summary>
    public static string GetHint(DecimalLimitsDto limits) => $"{Show(limits.Min)} to {Show(limits.Max)}";

    /// <summary>Null when the value is within the limits. An empty one is an error.</summary>
    public static string? GetErrorOfRequired(DecimalLimitsDto limits, decimal? value) =>
        value >= limits.Min && value <= limits.Max ? null : $"Must be {GetHint(limits)}.";

    /// <summary>Null when the value is within the limits, or empty.</summary>
    public static string? GetError(LimitsDto limits, decimal? value) =>
        value < limits.Min || value > limits.Max ? $"Must be {GetHint(limits)}." : null;

    /// <summary>Null when the value is within the limits. An empty one is an error.</summary>
    public static string? GetErrorOfRequired(LimitsDto limits, decimal? value) =>
        value is null ? $"Must be {GetHint(limits)}." : GetError(limits, value);

    /// <summary>Null when the value has no more decimals than this, or is empty.</summary>
    public static string? GetErrorOfDecimals(int decimals, decimal? value) =>
        value is { } number && decimal.Round(number, decimals) != number
            ? $"Must have at most {decimals} {(decimals == 1 ? "decimal" : "decimals")}."
            : null;

    private static string Show(decimal value) => value.ToString("0.##", Format.Culture);
}
